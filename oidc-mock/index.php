<?php
// Поддельный сервер OIDC для compat-тестов входа через JoinRPG.
//
// Нужен потому, что адрес сервера задаётся настройкой (JOINRPG_ID_BASE у PHP, JoinRpgOidc:Issuer
// у порта), а значит его можно увести на обычный HTTP — сертификат не требуется.
//
// Логика намеренно примитивная: email кодируется прямо в authorization code,
// чтобы тест управлял результатом входа, не договариваясь с сервером отдельно.
//
//   /connect/token      POST -> {"access_token": base64("token:<code>"), "id_token": ...}
//   /connect/user_info  GET  -> {"sub": ..., "email": "<code>", "email_verified": true}
//
// PHP-версия ходит только по этим двум адресам. Порту (OpenIddict) нужны ещё описание сервера,
// ключи и подписанный id_token с тем же nonce, что ушёл на первом шаге. Сервер первого шага
// не видит, поэтому тест дописывает nonce в code: "<email>~<nonce>".
//
// Особые значения code:
//   "deny-token" — сервер отвечает без access_token (обмен кода не удался);
//   "deny-email" — токен выдаётся, но user_info приходит без email;
//   "unverified:<email>" — почта на сервере входа не подтверждена.

header('Content-Type: application/json');

$path = parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH);
$issuer = 'http://' . $_SERVER['HTTP_HOST'] . '/';

// Каждый запрос записывается, чтобы тест мог проверить, что именно прислало
// приложение — в первую очередь code_verifier из PKCE.
function remember(string $endpoint, array $payload): void
{
    $line = json_encode(['endpoint' => $endpoint] + $payload) . "\n";
    @file_put_contents('/requests/requests.log', $line, FILE_APPEND | LOCK_EX);
}

function base64url(string $data): string
{
    return rtrim(strtr(base64_encode($data), '+/', '-_'), '=');
}

// Ключ подписи создаётся при первом обращении и живёт, пока жив контейнер.
function signing_key(): OpenSSLAsymmetricKey
{
    $lock = fopen('/tmp/oidc-key.lock', 'c');
    flock($lock, LOCK_EX);
    if (!file_exists('/tmp/oidc-key.pem')) {
        openssl_pkey_export(openssl_pkey_new(['private_key_bits' => 2048]), $pem);
        file_put_contents('/tmp/oidc-key.pem', $pem);
    }
    $key = openssl_pkey_get_private(file_get_contents('/tmp/oidc-key.pem'));
    fclose($lock);
    return $key;
}

// На joinrpg.ru sub — номер пользователя, и общий пакет требует числа.
function subject(string $code): string
{
    return (string)(crc32($code) & 0x7fffffff);
}

if ($path === '/.well-known/openid-configuration') {
    echo json_encode([
        'issuer' => $issuer,
        'authorization_endpoint' => $issuer . 'connect/authorize',
        'token_endpoint' => $issuer . 'connect/token',
        'userinfo_endpoint' => $issuer . 'connect/user_info',
        'jwks_uri' => $issuer . '.well-known/jwks',
        'grant_types_supported' => ['authorization_code'],
        'response_types_supported' => ['code'],
        'response_modes_supported' => ['query'],
        'scopes_supported' => ['openid', 'profile', 'email'],
        'subject_types_supported' => ['public'],
        'id_token_signing_alg_values_supported' => ['RS256'],
        'code_challenge_methods_supported' => ['S256'],
        'token_endpoint_auth_methods_supported' => ['client_secret_post'],
    ]);
    exit;
}

if ($path === '/.well-known/jwks') {
    $rsa = openssl_pkey_get_details(signing_key())['rsa'];
    echo json_encode(['keys' => [[
        'kty' => 'RSA',
        'use' => 'sig',
        'alg' => 'RS256',
        'kid' => 'compat',
        'n' => base64url($rsa['n']),
        'e' => base64url($rsa['e']),
    ]]]);
    exit;
}

if ($path === '/connect/token') {
    [$code, $nonce] = explode('~', $_POST['code'] ?? '', 2) + ['', ''];

    remember('token', [
        'code' => $code,
        'client_id' => $_POST['client_id'] ?? '',
        'client_secret' => $_POST['client_secret'] ?? '',
        'grant_type' => $_POST['grant_type'] ?? '',
        'redirect_uri' => $_POST['redirect_uri'] ?? '',
        'code_verifier' => $_POST['code_verifier'] ?? '',
    ]);

    if ($code === 'deny-token') {
        echo json_encode(['error' => 'invalid_grant']);
        exit;
    }

    $signed = base64url(json_encode(['alg' => 'RS256', 'typ' => 'JWT', 'kid' => 'compat'])) . '.'
        . base64url(json_encode([
            'iss' => $issuer,
            'aud' => $_POST['client_id'] ?? '',
            'sub' => subject($code),
            'iat' => time(),
            'exp' => time() + 600,
            'nonce' => $nonce,
        ]));
    openssl_sign($signed, $signature, signing_key(), OPENSSL_ALGO_SHA256);

    echo json_encode([
        'access_token' => base64url('token:' . $code), // заголовок Authorization — только ASCII
        'token_type' => 'Bearer',
        'expires_in' => 600,
        'id_token' => $signed . '.' . base64url($signature),
    ]);
    exit;
}

if ($path === '/connect/user_info') {
    // HTTP_AUTHORIZATION заполняется правилом из .htaccess; REDIRECT_ — это то же
    // значение после внутреннего перенаправления на index.php.
    $authorization = $_SERVER['HTTP_AUTHORIZATION']
        ?? $_SERVER['REDIRECT_HTTP_AUTHORIZATION']
        ?? '';
    $token = str_starts_with($authorization, 'Bearer ')
        ? base64_decode(strtr(substr($authorization, 7), '-_', '+/'))
        : '';

    remember('user_info', ['authorization' => $authorization]);

    $code = str_starts_with($token, 'token:') ? substr($token, 6) : '';

    if ($code === '' || $code === 'deny-email') {
        echo json_encode(['sub' => subject($code)]);
        exit;
    }

    $verified = !str_starts_with($code, 'unverified:');
    echo json_encode([
        'sub' => subject($code),
        'email' => $verified ? $code : substr($code, strlen('unverified:')),
        'email_verified' => $verified,
    ]);
    exit;
}

http_response_code(404);
echo json_encode(['error' => 'not_found', 'path' => $path]);
