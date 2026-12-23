# Портал (Portal)

Код — [src/KogdaIgra.Portal](../src/KogdaIgra.Portal). Основание — [ADR 0003](adr003-application-structure.md),
разделы 1, 4 и 6: Blazor Web App со статическим рендером, только UI, HTTP и композиция DI.

Сейчас это каркас: страница-заглушка, страница ошибки и пробы. Разделы сайта переносятся по
[плану readonly-версии](https://github.com/joinrpg/kogda-igra-net/issues/79).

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

## Настройки

Свои настройки — типизированные options (`AddOptions<T>().BindConfiguration(...)`), чтения `IConfiguration[...]`
по строке в коде быть не должно. Своих options пока нет, есть только настройки пакета.

| Ключ | Обязателен | Зачем |
|---|---|---|
| `ConnectionStrings:KogdaIgra` | да, без него приложение не стартует | основная база, общая с PHP-версией |
| `ConnectionStrings:DataProtection` | нет | ключи Data Protection в базе; без него ключи живут до перезапуска. Понадобится для входа |
| `HttpsRedirection:Enabled` | нет, по умолчанию `true` | `false` отключает редирект на https и HSTS |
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
utils/smoke-portal.sh                       # старт, пробы и главная на собранном образе
```

CI ([build.yml](../.github/workflows/build.yml)) собирает и проверяет образ на каждом PR, а после слияния в `master`
публикует его в Selectel Container Registry: `cr.selcloud.ru/joinrpg/kogda-igra-portal`, теги — версия и `latest`.

Пока в репозитории нет тега `v*`, версия всегда вида `0.1.0-master-c0000-sha<коммит>`: уникальна, но не растёт.
Выкладывать нужно по версии, а не по `latest`: при двух слияниях подряд его может перезаписать более старая сборка.
