# Хранилище (Dal)

Код — [src/KogdaIgra.Dal](../src/KogdaIgra.Dal), тесты — [src/KogdaIgra.Dal.Tests](../src/KogdaIgra.Dal.Tests).
Основание — [ADR 0003](adr003-application-structure.md), разделы 1, 2, 3 и 9. Устроено так же, как
`Bastilia.Rating.Database` в bastilia-rating, на тех же общих библиотеках `JoinRpg.Common.*`.

## Что внутри

| Что | Где |
|---|---|
| `KogdaIgraDbContext` — легаси-схема `ki_*`, связи без FK в БД, конвертеры типизированных id | `KogdaIgraDbContext.cs` |
| Сущности — таблицы как есть, с легаси-флагами (`DeletedFlag`, `ShowFlags`, `Mg`); `internal`, как и `DbSet` контекста: репозитории отдают наружу только доменные типы, а сам контекст публичен лишь для композиции и мигратора | `Entities/` |
| Перевод легаси-значений в домен | `Repositories/LegacyMapping.cs` |
| Справочники целиком в памяти, сборка `GameReferences`, фильтр регионов | `Repositories/ReferenceBook.cs` |
| Репозитории | `Repositories/*Repository.cs` |
| Регистрация: `services.AddKogdaIgraDal(configuration, environment)`, строка подключения `KogdaIgra` | `Registration.cs` |

Контекст регистрируется через `AddJoinEfCoreDbContext` (Npgsql, EntityFramework.Exceptions, health check
`KogdaIgra-db`). Репозитории берут короткоживущий контекст из `IDbContextFactory` на каждую операцию.

Миграций основной базы пока нет: её схему создаёт и меняет PHP-репозиторий (ADR 0003, раздел 9).

Таблицы OpenIddict — в отдельной служебной базе, `Auth/KogdaIgraAuthDbContext.cs`, миграции — в `Auth/Migrations`,
применяет их `KogdaIgra.Migrator`. Новая миграция, например после обновления OpenIddict:

```bash
dotnet ef migrations add <Имя> --project src/KogdaIgra.Dal --context KogdaIgraAuthDbContext --output-dir Auth/Migrations
```

## Что готово

- `IGeographyRepository` — чтение: макрорегионы, субрегионы, полигоны, типы игр.
- `IUserRepository` — учётка с правами по id, имени и почте. Почта сравнивается целиком без учёта
  регистра; одна почта у двух учёток — `InvalidDataException`, а не выбор наугад.
  Учётка без имени — тоже `InvalidDataException`, в том числе в `GetAll`.
  `SignIn` — вход: находит учётку по почте или создаёт её и пишет `lastvisit`. `GetOrCreateByEmail` — то же без
  отметки о входе. `FindProfile` — страница пользователя. Запись: `Grant`, `Revoke`, `TryChangeEmail`.
- `IGameRepository` — чтение: `GetGame`, `GetCard` (с историей изменений — по запросу), `List` по всем `GameListQuery`,
  `FindByAllrpgEvent`, `GetYears`, `GetChangedSince`.

- `IReviewRepository`, `IPhotoRepository` — чтение и запись: каждое изменение в одной транзакции с журналом и
  пересчётом `review_count` или `photo_count`. `IUserRepository.LinkAuthor` — привязка текстового автора.
- `IUpdateLogRepository` — `GetFeed`: все ленты `/lenta/*`. `GetEditorStatistics` — вместе с панелью управления (#92).
- Запись в журнал — `JournalQueries.WriteUpdates`: общая для всех репозиториев, повтор за 15 минут обновляет
  время прежней записи. Вызывать в одной транзакции с самим изменением.

Остальная запись (`Add`, `Save`, `SaveMerge`, `UpdateVkLikes`, полигоны) бросает
`NotImplementedException` или ещё не написана: её делает раздел, которому она нужна, вместе с `ki_years_cache`
и денормализованными счётчиками.

## Правила чтения

- **Даты** — правила домена, а не SQL оригинала: «прошла» — `DateRange.HasEnded`, пересечения —
  `DateRange.Overlaps` (#158). «Сегодня» и «сейчас» — `CalendarClock` (Москва), а не `NOW()` сервера БД.
- **Статусы** в условиях берутся из `GameStatusRules`, а не из `ki_status`.
- **Справочники** присоединяются в памяти. Игра без типа, полигона или субрегиона из справочника
  в списки не попадает: в PHP её так же отсекает `INNER JOIN`.
- **Справочники проверяются и в SQL** (`HasReferences`), а не только в памяти: иначе `LIMIT` у «лучших игр»
  считал бы не те строки, что PHP. Игра без статуса тоже отсекается, как `INNER JOIN ki_status`.
- **Регионы** — `RegionMapping` из PrimitiveTypes; `ki_sub_regions.region_id` не читается.
  Строка `ki_regions`/`ki_sub_regions`, которой нет в справочнике пакета, — `InvalidDataException`: справочник
  рассинхронизирован, и это надо чинить, а не прятать. Игра с неизвестным субрегионом не находится
  (`NotFound`, из списков пропадает) — как при `INNER JOIN` в PHP.
- **`show_flags`**: любое ненулевое значение — «скрыта», как в `calendar.php`. **`hidden_flag`** не читается
  (в проде всегда 0).
- **Грязные данные**: пустая строка — «не указано», `time = 0` — один день, невалидная почта — нет почты,
  `author_id = 0` — текстовый автор.
- **Журнал** игре не нужен: в PHP `_get_games` прячет игру без записей в `ki_updates`, Dal — нет
  (см. [реестр расхождений](divergences.md)).

## Полигон «Неизвестен»

Полигон 0 «Неизвестен» — значение по умолчанию у новых игр, в проде на нём 1 947 игр. Поэтому он обрабатывается
особо (`Polygon.UnknownId`, `Polygon.Unknown` в домене):

- его регион всегда `null` — место не выбрано, что бы ни лежало в `sub_region_id`;
- если строки 0 в `ki_polygons` нет, Dal подставляет заглушку сам, и игры на нём не пропадают;
- пустой `ki_games.polygon` читается как он же;
- игры на нём всегда стоят в очереди «нет полигона», даже если у строки сброшен `meta_polygon`.

Прочие полигоны с `sub_region_id` 0 или `NULL` (значение по умолчанию в схеме, `intval` в `do_polygon_update`)
тоже не пропускаются, а читаются с `Polygon.Region = null`. Регион игры от полигона не зависит, у неё он свой.

## Тесты

`KogdaIgra.Dal.Tests` — исключение из правила «тест против PHP» (AGENTS.md). Фикстура `SeededDatabase`
поднимает Postgres 15.18, читает схему из `/db-init` образа PHP-версии (тот же `KOGDA_IGRA_IMAGE`, что у
compat-тестов), применяет её и засевает `db/testdata/games.sql`. Код харнесса — те же файлы, что у compat-тестов
(`DatabaseSchema.cs`, `TestData.cs`, `RepositoryLayout.cs`, подключены ссылками). База одна на весь
прогон, поэтому тест записи работает только со строками, которые сам и завёл.

Ожидания — то, что по этим данным показывает PHP-версия, или доменное правило, если оно сознательно с PHP
расходится (тогда тест говорит об этом в комментарии). Без Docker тесты локально пропускаются, в CI падают.
