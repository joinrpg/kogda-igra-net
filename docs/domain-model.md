# Доменная модель

Код — [src/KogdaIgra.Domain](../src/KogdaIgra.Domain), тесты правил —
[src/KogdaIgra.Domain.Tests](../src/KogdaIgra.Domain.Tests). Почему модель устроена именно так и
какие варианты отброшены — [ADR 004](adr004-domain-model.md). Открытые вопросы —
[domain-model-questions.md](domain-model-questions.md).

Проект зависит только от `JoinRpg.Common.PrimitiveTypes` (+ его source generator). Ни ASP.NET,
ни EF Core, ни Npgsql. Целевая платформа — `net11.0`: закрытые иерархии (`closed record`) и
объединения (`union`) требуют рантайм-типов .NET 11.

## Карта пространств имён

| Папка | Что внутри |
|---|---|
| `Ids/` | Типизированные ключи `[TypedEntityId]` — по одному на таблицу и внешний `AllrpgEventIdentification`; id игры — пакетный `KogdaIgraIdentification` |
| `Games/` | Агрегат `Game` и его части, статусы, расписание, модерация, `GameLookup` |
| `Geography/` | `MacroRegionInfo`, `RegionInfo` (номера — `MacroRegion`/`Region` из пакета), `Polygon`, фильтр регионов |
| `Reviews/`, `Media/`, `Authors/` | Рецензии, фото/видео, автор-объединение `ContentAuthor` |
| `Users/` | `SiteUser`, привилегии, `Viewer` — все проверки прав |
| `Journal/` | Журнал изменений `ki_updates`: типы событий, субъекты, правило схлопывания |
| `Suggestions/` | Ссылки на анонсы от посетителей |
| `Problems/` | Очереди проблем `/edit/problems/*` как чистые предикаты |
| `Calendar/` | Часы календаря, read-модели для гридов и карточек, запросы списков, статистика |
| `Repositories/` | Интерфейсы хранилища (реализация будет в `KogdaIgra.Dal`) |

## Агрегат «Игра»

Части игры разделены **по тому, кто их меняет**, а не по таблицам. Эти же части становятся
секциями формы редактирования.

```mermaid
classDiagram
    direction LR
    class Game {
        KogdaIgraIdentification Id
        GetDisplayedStatus(today) DisplayedStatus
        SaveByEditor(description, editorial) (Game, events)
        Delete() (Game, event)
        MarkAsPassed() (Game, event)
        Absorb(duplicate) Game
        Reschedule(date, keepOld) Game
    }
    class GameDescription {
        <<любой посетитель>>
        GameName Name
        string? Site
        GameTypeIdentification TypeId
        Region Region
        PolygonIdentification PolygonId
        string MasterGroup
        Email? Email
        int? PlayersCount
        GameSocialLinks Social
    }
    class GameEditorialData {
        <<только редактор>>
        GameStatus Status
        GameVisibility Visibility
        bool HideEmail
        string? EditorComment
        AllrpgEventIdentification? AllrpgEventId
    }
    class GameSchedule {
        <<кнопки дат>>
        ImmutableArray~DateRange~ Dates
        DateRange Current
        Previous
        Postpone(date)
        CorrectCurrent(date)
        Remove(order)
        Move(order, direction)
        Absorb(other)
    }
    class DateRange {
        <<PrimitiveTypes>>
        DateOnly Begin
        DateOnly End
        int DurationDays
        HasEnded(today)
        Overlaps(other)
    }
    class GameModeration {
        <<closed>>
    }
    class PendingModeration
    class Published
    class Deleted
    class GameStats {
        <<только чтение>>
        int ReviewCount
        int PhotoCount
        int VkLikes
        DateTimeOffset? LastUpdated
    }
    Game *-- GameDescription
    Game *-- GameEditorialData
    Game *-- GameSchedule
    Game *-- GameModeration
    Game *-- GameStats
    GameSchedule *-- "1..*" DateRange
    GameModeration <|-- PendingModeration
    GameModeration <|-- Published
    GameModeration <|-- Deleted
```

### Жизненный цикл записи

`deleted_flag` → `GameModeration`. Слияние выводит запись из жизненного цикла игры: `do_game_merge`
переносит все даты дубликата в основную игру, и от него остаётся только `redirect_id`. Такая запись —
уже не `Game`, поэтому поиск по id возвращает `GameLookup<T>`:

| Вариант | Когда |
|---|---|
| `Found(Game)` | у записи есть дата `order = 0` |
| `Redirect(Target)` | `redirect_id` задан (в проде — 41 запись, у всех `deleted_flag = 1` и нет дат) |
| `NotFound` | нет такого id или у записи нет дат (48 удалённых игр; PHP их тоже нигде не показывает) |

В PHP редирект не работает вовсе: страница игры ищет её вместе с датой и слитую запись не находит
([#163](https://github.com/joinrpg/kogda-igra/issues/163)).

```mermaid
stateDiagram-v2
    [*] --> PendingModeration: посетитель предлагает игру\n(GameSuggested, письмо редакторам)
    [*] --> Published: редактор добавляет игру\n(GameAdded)
    PendingModeration --> Published: редактор сохраняет форму\n(GameApproved)
    PendingModeration --> Deleted: «Удалить»\n(GameDeleted)
    Published --> Deleted: «Удалить»\n(GameDeleted)
    Deleted --> Published: редактор сохраняет форму\n(GameRestored)
    Published --> Redirect: слияние дубликата\n(тип события — в #154)
    Redirect --> [*]
    note right of Redirect: не Game, а GameLookup.Redirect
```

### Расписание

`ki_game_date.order` — это индекс в `GameSchedule.Dates`. 0 — текущая дата, дальше — прежние,
от свежей к старой. Календарь показывает игру **на каждой** дате: на прежних — «Перенесена!».

```mermaid
flowchart LR
    subgraph До
        A0["0: 15–17 июля"]
    end
    subgraph "Postpone(10 августа)"
        B0["0: 10 августа"] --- B1["1: 15–17 июля"]
    end
    subgraph "CorrectCurrent(10 августа)"
        C0["0: 10 августа"]
    end
    subgraph "Move(1, Up)"
        D0["0: 15–17 июля"] --- D1["1: 10 августа"]
    end
    A0 --> B0
    A0 --> C0
    B1 --> D0
```

### Сохранение формы редактором

`Game.SaveByEditor` — перенос `do_game_update`: чистая функция, которая возвращает новую версию
игры и события журнала. Сервис затем применяет к каждому событию `UpdateLogPolicy.ShouldMergeInto`
и сохраняет всё одной транзакцией.

```mermaid
sequenceDiagram
    participant Portal
    participant Service as KogdaIgra.Services
    participant Game
    participant Policy as UpdateLogPolicy
    participant Repo as IGameRepository
    Portal->>Service: GameInput
    Service->>Service: ParseDescription() / ParseEditorial()
    alt есть ошибки
        Service-->>Portal: InputResult.Invalid(FieldError[])
    else ввод корректен
        Service->>Repo: GetGame(id)
        Service->>Game: SaveByEditor(description, editorial)
        Game-->>Service: (Game, [GameApproved|GameRestored]?, [GameStatusChanged]?, [GameDescriptionChanged]?)
        loop каждое событие
            Service->>Policy: ShouldMergeInto(last, record, actor, now)
        end
        Service->>Repo: Save(game, events)
        Note over Repo: + ki_years_cache,<br/>+ удаление ki_add_uri по allrpg_info_id
        Service-->>Portal: Valid
    end
```

## Справочники и связи

```mermaid
erDiagram
    MacroRegionInfo ||--o{ RegionInfo : "RegionMapping.ToMacroRegion"
    RegionInfo |o--o{ Polygon : "Region?"
    RegionInfo ||--o{ Game : "Description.Region"
    Polygon ||--o{ Game : "Description.PolygonId"
    GameType ||--o{ Game : "Description.TypeId"
    Game ||--o{ Review : "GameId"
    Game ||--o{ Photo : "GameId"
    SiteUser |o--o{ Review : "ContentAuthor"
    SiteUser |o--o{ Photo : "ContentAuthor"
    SiteUser ||--o{ UpdateLogEntry : "Actor.User"
    Game |o--o{ UpdateLogEntry : "UpdateSubject"
    GameSuggestion |o--o{ UpdateLogEntry : "UpdateSubject.Suggestion"
```

Внешних ключей в БД нет — связи в модели существуют только как типизированные id.
Справочники (`GameType`, `Polygon`, `RegionInfo`, `MacroRegionInfo`) живут **вне** агрегата `Game`: игра
хранит id, а read-модели (`GameReferences`) приносят уже найденные записи. Номера регионов — перечисления
`Region` (субрегион) и `MacroRegion` из PrimitiveTypes, общие с joinrpg.ru; принадлежность субрегиона
макрорегиону — `RegionMapping` оттуда же.

## Журнал

```mermaid
classDiagram
    class UpdateLogEntry {
        UpdateLogEntryIdentification Id
        UpdateType Type
        Actor Actor
        DateTimeOffset Timestamp
        UpdateSubject Subject
        string? Message
    }
    class Actor {
        <<closed>>
    }
    class `Actor.User` {
        SiteUserIdentification UserId
    }
    class `Actor.Anonymous` {
        string? IpAddress
    }
    class UpdateSubject {
        <<closed>>
        KogdaIgraIdentification? RelatedGameId
    }
    class UpdateType {
        <<enum + extension-свойства>>
        IsPolygonEvent / IsPhotoEvent / IsReviewEvent
        IsGameEvent / IsAdvertised
        PublicFeedTemplate
    }
    UpdateLogEntry --> Actor
    UpdateLogEntry --> UpdateSubject
    UpdateLogEntry --> UpdateType
    Actor <|-- `Actor.User`
    Actor <|-- `Actor.Anonymous`
    UpdateSubject <|-- Game
    UpdateSubject <|-- Polygon
    UpdateSubject <|-- Review
    UpdateSubject <|-- Photo
    UpdateSubject <|-- User
    UpdateSubject <|-- Suggestion
    UpdateSubject <|-- Site
```

## Формы, карточки, гриды

| Сценарий | Тип | Откуда |
|---|---|---|
| Форма игры (ввод) | `GameInput` → `InputResult<GameDescription>`, `GameEditorialData`, `InputResult<DateRange>` | `KogdaIgra.Services`: Portal перекладывает свою модель формы в `GameInput` |
| Форма игры (начальные значения) | `Game` — по секциям `Description` / `Editorial` / `Schedule` | `IGameRepository.GetGame` → `GameLookup<Game>` |
| Новая игра | `NewGame.ByEditor` / `NewGame.ByVisitor` | |
| Карточка `/game/{id}` | `GameCard` = `Game` + справочники + рецензии + медиа + пересечения (`GameRow`) + история | `IGameRepository.GetCard` → `GameLookup<GameCard>` (редирект — на страницу основной игры) |
| Грид календаря | `GameRow` — по строке на каждую дату игры в этом году, прежняя — «Перенесена!» | `List(GameListQuery.MainCalendar)` |
| Удалённые, модерация | `GameRow` — по строке на каждую дату; слитая запись — строка без даты | `List(GameListQuery.Deleted / PendingModeration)` |
| Очереди проблем, поиск, лучшие игры | `GameRow` (текущая дата) | `List(GameListQuery.*)` |
| Бейджи проблем в карточке | `GameProblemDetector.Detect` | чистая функция над `Game` |
| Ленты `/lenta/*`, история | `UpdateFeedItem` (игра — `GameRow`) | `IUpdateLogRepository.GetFeed` |
| Права в UI | `Viewer.CanSee` / `VisibleEmail` / `CanEdit(photo)`… | `Viewer` из сессии |

Гриды получают узкую `GameRow` (вопрос 44): только то, что выводят `Calendar::write_calendar` и `BestCalendar`, без
расписания, комментария редактора, связи с allrpg.info и модерации. Карточка — весь агрегат; её
`GameCard.Row` — та же строка для общих с гридом частей разметки.

## Таблица → домен

| Таблица / колонка | Домен |
|---|---|
| `ki_games.id` | `KogdaIgraIdentification` |
| `name`, `uri`, `type`, `sub_region_id`, `polygon`, `mg`, `email`, `players_count`, `vk_club`, `telegram_*`, `lj_comm`, `fb_comm` | `GameDescription` (`email` — с trim; невалидная, до чистки в #161, читается как `null`) |
| `status`, `show_flags`, `hide_email`, `comment`, `allrpg_info_id` | `GameEditorialData` |
| `deleted_flag` | `GameModeration` |
| `redirect_id` | `GameLookup<T>.Redirect` — слитая запись не читается как `Game` |
| `review_count`, `photo_count`, `vk_likes`, `MAX(ki_updates.update_date)` | `GameStats` |
| `ki_game_date` (`begin`, `time`, `order`) | `GameSchedule` / `DateRange.FromDuration` (`time = 0` читается как 1 — `DateRange.FromUserInput`, #161) |
| `ki_game_date.hidden_flag`, `game_date_id` | не переносятся (в проде `hidden_flag` всегда 0) |
| `ki_status` | `GameStatus` + `GameStatusRules` (код, а не данные) |
| `ki_game_types` | `GameType` (данные) |
| `ki_regions`, `ki_sub_regions` | `MacroRegionInfo`, `RegionInfo`; id — `MacroRegion`, `Region` из пакета. Псевдорегион «Все игры» (`region_id = 1`) и `ki_sub_regions.region_id` (берётся из `RegionMapping`) не читаются |
| `ki_polygons` | `Polygon` (`deleted_flag` не переносится — в проде всегда 0; `sub_region_id` 0/`NULL` — `Region = null`; 0 «Неизвестен» — `Polygon.UnknownId`, есть всегда, см. [dal.md](dal.md)) |
| `ki_review` | `Review`, `ReviewLocation`, `ContentAuthor` |
| `ki_photo` | `Photo`, `MediaLink`, `ContentAuthor` |
| `users`, `user_privs`, `privs` | `SiteUser`, `Privilege` (`users.editor_flag` не переносится — в проде всегда 0) |
| `ki_updates`, `ki_update_types` | `UpdateLogEntry`, `UpdateType` |
| `ki_add_uri` | `GameSuggestion`, `GameSuggestionSource` |
| `ki_years_cache` | нет в домене — производный индекс, забота Dal |
| `ki_zayavka_allrpg` | не переносится — синхронизация мертва с 2022 года ([#162](https://github.com/joinrpg/kogda-igra/issues/162)) |
| `old_games`, `news`, `news_tags`, `tags` | не переносятся — пусто или мёртвое наследие bastilia ([#161](https://github.com/joinrpg/kogda-igra/issues/161)) |

## Что уже покрыто тестами

`KogdaIgra.Domain.Tests` — 52 unit-теста на правила, перенесённые из PHP: «текущий год» и
московское время, «прошла» и пересечения дат, операции расписания (включая слияние), порядок событий
журнала при сохранении, схлопывание журнала, нормализация соцсетей, разбор ссылок allrpg и медиа,
права фотографа, очереди проблем. Каждый тест ссылается на функцию-источник в PHP, а где порт
сознательно расходится с ней — на issue в joinrpg/kogda-igra. Разбор формы и ошибки по полям —
в `KogdaIgra.Services.Tests`.
