#!/usr/bin/env bash
# Проверяет собранный образ портала: стартует, видит базу, отвечает на пробы и отдаёт страницу.
# Поднимает свой Postgres в отдельной сети и всё за собой убирает. Схема — из образа PHP-версии,
# как в compat-тестах: меню на каждой странице читает регионы и годы из базы.
#
# Служебные таблицы для входа создаёт в той же СУБД образ мигратора.
#
#   utils/smoke-portal.sh [образ портала] [образ мигратора]
set -euo pipefail

image="${1:-joinrpg/kogda-igra-portal:latest}"
migrator="${2:-joinrpg/kogda-igra-migrator:latest}"
php_image="${KOGDA_IGRA_IMAGE:-ghcr.io/joinrpg/kogda-igra:latest}"
name="kogda-igra-smoke-$$"

cleanup() {
  docker rm -f -v "$name-app" "$name-db" "$name-php" > /dev/null 2>&1 || true
  docker network rm "$name" > /dev/null 2>&1 || true
}
trap cleanup EXIT

docker network create "$name" > /dev/null
docker create --name "$name-php" "$php_image" > /dev/null
docker create --name "$name-db" --network "$name" -e POSTGRES_PASSWORD=smoke postgres:15.18 > /dev/null
docker cp "$name-php:/db-init/." - | docker cp - "$name-db:/docker-entrypoint-initdb.d"
docker start "$name-db" > /dev/null
docker run -d --name "$name-app" --network "$name" -p 127.0.0.1::8080 \
  -e "ConnectionStrings__KogdaIgra=Host=$name-db;Database=postgres;Username=postgres;Password=smoke" \
  "$image" > /dev/null

fail() {
  echo "ОШИБКА: $1" >&2
  docker logs "$name-app" >&2 || true
  exit 1
}

address="$(docker port "$name-app" 8080/tcp | head -n 1)" || fail "контейнер не запустился"

# Проверяется тело, а не только код: без базы ready отвечает Degraded, но тоже с HTTP 200.
ready=""
for _ in $(seq 30); do
  ready="$(curl -fsS --max-time 5 "http://$address/health/ready" 2> /dev/null || true)"
  [ "$ready" = "Healthy" ] && break
  sleep 1
done
[ "$ready" = "Healthy" ] || fail "/health/ready: '$ready' вместо Healthy"

live="$(curl -fsS --max-time 5 "http://$address/health/live")" || fail "/health/live не отвечает"
[ "$live" = "Healthy" ] || fail "/health/live: '$live' вместо Healthy"

# Заголовок — как от прокси; без него страница ответит редиректом на https.
get() {
  curl -fsS --max-time 10 --compressed -H 'X-Forwarded-Proto: https' "http://$address/$1"
}

page="$(get "")" || fail "главная не открывается"
[[ "$page" == *'href="/msk/"'* ]] || fail "в меню нет регионов из базы"
[[ "$page" == *'id="calendar"'* ]] || fail "на главной нет календаря"

# Имя файла стилей содержит отпечаток, и лежит он в образе ещё и сжатым.
stylesheet="$(grep -o 'default[^"]*\.css' <<< "$page" | head -n 1)"
[[ "$(get "$stylesheet")" == *".menu_strip"* ]] || fail "стили /$stylesheet не отдаются"

# К этому моменту база точно готова: портал её уже видел.
service_db="Host=$name-db;Database=service;Username=postgres;Password=smoke"
docker run --rm --network "$name" \
  -e "ConnectionStrings__KogdaIgraAuth=$service_db" -e "ConnectionStrings__DataProtection=$service_db" \
  "$migrator" > /dev/null || { echo "ОШИБКА: мигратор завершился с кодом $?" >&2; exit 1; }
tables="$(docker exec "$name-db" psql -U postgres -d service -Atc '\dt')"
[[ "$tables" == *OpenIddictTokens* && "$tables" == *DataProtectionKeys* ]] || fail "мигратор не создал таблицы: $tables"

echo "Образы $image и $migrator работают"
