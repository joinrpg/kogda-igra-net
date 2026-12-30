# Портал (Portal)

Код — [src/KogdaIgra.Portal](../src/KogdaIgra.Portal). Основание — [ADR 0003](adr003-application-structure.md),
разделы 1, 4 и 6: Blazor Web App со статическим рендером, только UI, HTTP и композиция DI.

Готовы общий макет, календарь с регионами, годами и популярными играми, `/archive/`, `/about/`, служебные страницы,
статика и старые адреса. Остальные разделы переносятся по [плану readonly-версии](https://github.com/joinrpg/kogda-igra-net/issues/79).

## Как устроена страница

- Страница оборачивает содержимое в `SitePage` — это `TopMenu` из `top_menu.php`: заголовок, объявление, шапка, меню.
  `<SitePage Title="О нас">` — обычная страница, `Year` и `Region` включают режим календаря. Макет Blazor
  (`MainLayout`) пуст: передать ему параметры страница не может.
- Страница ошибки `SitePage` не использует: меню читает базу, а она могла и быть причиной ошибки.
- Регионы и годы меню кешируются на 5 минут (`SiteMenuDataProvider`).
- Ненайденный адрес любым методом показывает `NotFound.razor` со статусом 404.
- Таблица игр — `GameGrid`, одна на календарь, поиск и очереди проблем: ей передают строки `GameRow`, а скрытые игры
  и почту она отсеивает сама.
- Кто открыл страницу — `CurrentUser`: в cookie только номер учётки, сама она и права читаются из базы раз на запрос.
  Закрытая страница помечается политикой с именем привилегии: `[Authorize(Policy = nameof(Privilege.EditGames))]`;
  без права или без входа — редирект на `/`, как в PHP. Страницу ошибки от `CurrentUser` держать подальше: он ходит в базу.
- Адреса календаря (`/msk/2020/`, `/best/…`) — в `CalendarAddress.cs`, все они открывают `Home.razor`.
- Тега `<base>` в `App.razor` нет намеренно: с ним ссылки вида `#jul` вели бы на главную.
- Старые домены и адреса из `.htaccess` — в `LegacyUrls.cs`. Правила разделов переезжают вместе с разделами.
- `wwwroot` — копия статики PHP-версии. На стили ссылаться через `@Assets["default.css"]`: в адресе будет отпечаток
  содержимого, замена `?v=` из PHP. Сжатые копии появляются только при публикации, поэтому сборка из `artifacts/bin`
  с `ASPNETCORE_ENVIRONMENT=Production` отдаёт браузеру пустые стили; локально запускать через `dotnet run`.

## Инфраструктура

Логи, OpenTelemetry, forwarded headers, редирект на https, health checks и `robots.txt` подключает один
вызов `builder.AddJoinWebPlatform(...)` из `JoinRpg.Common.WebInfrastructure`. `UseForwardedHeaders` и
`UseHttpsRedirection` руками не вызывать: пакет сам ставит их в начало конвейера.

| Адрес | Что отвечает |
|---|---|
| `/health/live` | приложение запущено |
| `/health/ready` | `Healthy`; если база недоступна — `Degraded`, **тоже с HTTP 200** |
| `/health` | все проверки, JSON |
| `/metrics` | метрики для Prometheus |

## Вход

Вход — `AddJoinRpgAuthentication` из `JoinRpg.Common.WebInfrastructure`, обёрнутый в `Auth/JoinRpgLogin.cs`:

- `/login/joinrpg/` и `/login` начинают вход, `/signin-joinrpg` — адрес возврата, `/logout` — выход. Адрес возврата
  каждой среды нужно разрешить клиенту на id.joinrpg.ru.
- Учётку по почте находит или создаёт `SiteLoginHandler`. Почта обязана быть подтверждена на joinrpg.ru: по ней
  решается, в чью учётку пустить. Отказ показывает `/login/failed`, прочие ошибки возвращают на главную, как в PHP.
- Служебные таблицы создаёт и обновляет `KogdaIgra.Migrator`; его запускают до портала. Основную базу он не трогает.
- Реплика портала должна быть одна: незавершённый вход зашифрован ключом, который общий пакет создаёт в контейнере
  (`AddDevelopmentEncryptionCertificate`). Начатый вход не переживает и перезапуск: придётся нажать «Войти» ещё раз.
- Каждое начало входа — строка в `OpenIddictTokens`, старые пока никто не удаляет. От роботов `/login` закрыт в `robots.txt`.
- Журнал OpenIddict приглушён до `Warning`: на уровне `Information` он пишет почту вошедших.

```bash
ConnectionStrings__KogdaIgraAuth=… ConnectionStrings__DataProtection=… dotnet run --project src/KogdaIgra.Migrator
```

## Настройки

Свои настройки — типизированные options (`AddOptions<T>().BindConfiguration(...)`), чтения `IConfiguration[...]`
по строке в коде быть не должно. Свои — `SiteOptions` (секция `Site`), остальные принадлежат пакету.

| Ключ | Обязателен | Зачем |
|---|---|---|
| `ConnectionStrings:KogdaIgra` | да, без него приложение не стартует | основная база, общая с PHP-версией |
| `ConnectionStrings:DataProtection` | нет | ключи Data Protection в базе; без него ключи живут до перезапуска, и все выходят из учёток |
| `ConnectionStrings:KogdaIgraAuth` | если включён вход | таблицы OpenIddict; база может быть той же, что у `DataProtection`, но не основной |
| `JoinRpgOidc:ClientId`, `JoinRpgOidc:ClientSecret` | нет | клиент на id.joinrpg.ru. Без секции `JoinRpgOidc` сайт работает, но войти нельзя |
| `JoinRpgOidc:Issuer` | нет, по умолчанию `https://id.joinrpg.ru/` | адрес сервера входа |
| `HttpsRedirection:Enabled` | нет, по умолчанию `true` | `false` отключает редирект на https и HSTS |
| `Site:AllowHttpLogin` | нет, по умолчанию `false` | `true` разрешает вход по http; только для тестов и локального запуска |
| `Site:Host` | нет, по умолчанию `kogda-igra.ru` | публичный адрес (`SITENAME_HOST` в PHP), из него собирается почта редакции |
| `Site:EditorsEmail` | нет, по умолчанию `rpg@<Site:Host>` | почта редакции, если сайт открыт на другом адресе (бета) |
| `Site:Banner` | нет | объявление над меню (`SITE_BANNER`), уровень — в начале: `INFO:`, `WARN:`, `DANGER:` |
| `Site:YandexMetrikaId` | нет | счётчик Яндекс.Метрики; без него счётчика нет. На проде — `100288537` |
| `Site:VkAppId` | нет | приложение ВКонтакте для кнопки «Нравится» на странице игры; без него кнопки нет. На проде — `2118784` |
| `RobotsTxt:DisallowAll` | нет, по умолчанию `false` | `true` закрывает сайт от индексации через `robots.txt` |

## Локальный запуск

База — из `docker-compose.yml` PHP-репозитория (`docker compose up -d kogda-db`), строка подключения к ней уже
в `appsettings.Development.json`.

```bash
dotnet run --project src/KogdaIgra.Portal   # http://localhost:5080
```

## Образ

Dockerfile нет: образ собирает SDK, как в bastilia-rating и TwilightRandom.

```bash
dotnet publish src/KogdaIgra.Portal --os linux --arch x64 -c Release -t:PublishContainer
dotnet publish src/KogdaIgra.Migrator --os linux --arch x64 -c Release -t:PublishContainer
utils/smoke-portal.sh                       # мигратор, старт, пробы и главная на собранных образах
```

CI ([build.yml](../.github/workflows/build.yml)) собирает и проверяет образ на каждом PR, а после слияния в `master`
публикует в Selectel Container Registry: `cr.selcloud.ru/joinrpg/kogda-igra-portal` и `…/kogda-igra-migrator`, теги — версия и `latest`.
На время переезда в Yandex Cloud образ портала (мигратор — пока нет) с теми же тегами уходит и в Yandex Container Registry:
`cr.yandex/crp3fr717nr1rn78qeij/kogda-igra-portal`. Вход туда — через GitHub OIDC (environment `yc-registry`), секрет не нужен.

Версия считается от последнего тега `v*`: после `v2027.1` это `2027.1.N`, где N — число коммитов в master после тега.
Выкладывать нужно по версии, а не по `latest`: при двух слияниях подряд его может перезаписать более старая сборка.
