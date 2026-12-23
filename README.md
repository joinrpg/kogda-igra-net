# kogda-igra-net

Порт сайта [kogda-igra.ru](https://kogda-igra.ru) — календаря ролевых игр (LARP) — с PHP на
ASP.NET Core 10.

Оригинал живёт в отдельном репозитории (`joinrpg/kogda-igra`) и остаётся источником истины по
поведению до конца миграции. Порт делается «1=1»: сначала буквальное повторение поведения, потом
нормальная архитектура.

## Статус

Ранняя стадия. В репозитории пока есть только **compat-харнесс** — тестовый проект
`src/KogdaIgra.CompatTests`, который поднимает PHP-версию в Docker вместе с Postgres и гоняет по ней
тесты. Портал на ASP.NET Core пока только каркас ([docs/portal.md](docs/portal.md)).

Схема БД (`db/`) сконвертирована из legacy-дампов PHP-репозитория и накатывается тестами на чистый
Postgres.

## Быстрый старт

```bash
dotnet build
dotnet test     # нужен только запущенный Docker
```

Образ PHP-версии (`ghcr.io/joinrpg/kogda-igra:latest`) публичный и тянется анонимно — настраивать
ничего не надо. Как подменить его локально собранным — в [docs/compat-tests.md](docs/compat-tests.md).

## Документация

Оглавление — [docs/README.md](docs/README.md).

## Лицензия

См. [LICENSE.MD](LICENSE.MD).
