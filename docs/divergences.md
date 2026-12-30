# Реестр расхождений

Места, где порт сознательно **не** повторяет PHP-оригинал. Основание —
[ADR 0003, раздел 7](adr003-application-structure.md#7-реестр-расхождений): «1=1» из ADR 0001 —
правило с исключениями, и исключения перечисляются здесь, а не решаются каждый раз заново.

Правила:

- Каждая запись — что делает PHP, что делает порт, почему, ссылка на issue.
- Compat-тест, закрепляющий поведение, которое порт не воспроизводит,
  помечается `[PhpOnly(reason, issue)]` (ADR 0003). В колонке «Тесты» — какие именно.
- Расхождение, которое ещё обсуждается, сюда не попадает — оно живёт в
  [вопросах по доменной модели](domain-model-questions.md) до решения.
- Если баг починили в PHP, запись удаляется: поведение снова «1=1», тест переписывается под
  исправленный оригинал (так было с `/archive/`, [#69](https://github.com/joinrpg/kogda-igra/issues/69)).

## Поломки PHP: порт работает, а не падает

| Где | PHP | Порт | Issue | Тесты |
|---|---|---|---|---|
| `/api/allrpg-info/*` | fatal error на обоих эндпоинтах | поиск игры по событию работает; привязка (`update-allrpg.php`) пишет в базу и появится в [#110](https://github.com/joinrpg/kogda-igra-net/issues/110), до этого — 404 | [#74](https://github.com/joinrpg/kogda-igra/issues/74) | `CanonicalApiUrlTests.ShortAllrpgUrlHitsTheBrokenEndpoint`, `AllrpgApiTests` (кроме `ExistingLinksStillWorkForOtherEndpoints`) |
| Повторная выдача права (`/edit/users/`) | в страницу утекает ошибка базы о первичном ключе | ничего не меняется, «Привилегия предоставлена» | нет | `UserAdminTests.GrantingTwiceLeaksPrimaryKeyError` |
| Фото на странице игры | картинка — `/photo/preview/<id>`, адрес отвечает 404: обработчика нет | картинка берётся прямо по ссылке на фото, `/photo/preview/` нет. Если по ссылке альбом, картинки не будет | [#75](https://github.com/joinrpg/kogda-igra/issues/75) | `PhotoAndHelpTests.GamePageEmbedsPhotoWithBrokenPreviewLink` |
| `/edit/merge/` | три fatal error на PHP 8, проверка прав после операции | слияние работает, права проверяются до | [#76](https://github.com/joinrpg/kogda-igra/issues/76) | `MergePageTests.AnyUsefulParameterCausesServerError` |
| `/api/game/update-likes` | при недоступном VK пишет в `vk_likes` ноль | при ошибке не пишет ничего | [#77](https://github.com/joinrpg/kogda-igra/issues/77) | `VkLikesApiTests.UnreachableVkZeroesStoredLikes`, `VkLikesApiTests.EndpointIsOpenToAnyone` |
| `/edit/photo/` | падает на фото без автора-пользователя (`get_user_by_id(NULL)`), в том числе у фотомодератора на форме нового фото | автор — `ContentAuthor`, оба варианта обрабатываются | [#81](https://github.com/joinrpg/kogda-igra/issues/81) | `PhotoAndHelpTests.PhotoWithoutRegisteredAuthorBreaksEditPage` |
| Свои фото доверенного фотографа | открыть или удалить не может: `can_edit_photo` читает переменную, которой в функции нет | правит и удаляет свои | нет | нет |
| Превью на `/edit/photo/` | файл сохраняется по пути старого хостинга, которого нет | поля для файла нет, а ссылка на фото обязательна: картинка берётся по ней | [#75](https://github.com/joinrpg/kogda-igra/issues/75) | нет |
| `/help-needed/` | обрывается на fatal error (не подключён `logic.php`) | страница целиком | [#82](https://github.com/joinrpg/kogda-igra/issues/82) | `PhotoAndHelpTests.HelpNeededPageIsTruncatedByFatalError` |
| Ссылки в «Списке МГ» (`/data/mg/`) | пробел в адресе записан как `+`, поиск ищет сам плюс и ничего не находит | ссылка находит игры группы | нет | `PublicListingTests.MasterGroupLinkWithSpaceFindsNothing` |
| Удаление фото (`delete_photo`) | `DELETE ki_photo FROM ki_photo` — синтаксис MySQL, транзакция откатывается, фото остаётся; в журнал (если бы дошло) — тип 15 «Добавлен» | фото удаляется, в журнал — 17 «Удален фотоотчет» | [#153](https://github.com/joinrpg/kogda-igra/issues/153) | нет |
| «Стереть запросы от IP» (`remove_by_ip`, `/lenta/ip/`) | `UPDATE … INNER JOIN` — синтаксис MySQL, падает | кнопки и операции нет | [#155](https://github.com/joinrpg/kogda-igra/issues/155) | нет |
| Заявки allrpg.info (`/edit/zayavka/allrpg/`, «Заявиться» и iframe на странице игры) | синхронизация мертва с 2022 года, кнопка не показывается ни у одной игры | страницы, кнопки и `ki_zayavka_allrpg` нет | [#162](https://github.com/joinrpg/kogda-igra/issues/162) | `PhotoAndHelpTests.AllrpgSubmissionQueueRequiresModerator` |

## Маршрутизация

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| `/edit/users/?id=…`, `/help-needed/email/?id=…` | правило `.htaccess` без флага `[QSA]` совпадает с пустым id и затирает строку запроса; `/edit/users/` при этом отдаёт текст ошибки Postgres с HTTP 200 | id из строки запроса принимается; `/edit/users/` без id — своя учётка, с неизвестным или нечисловым id — 404 | `UserAdminTests.QueryStringFormLeaksDatabaseError`, `PhotoAndHelpTests.HelpNeededFormIgnoresQueryStringId` |
| `/novice/spb/` | памятка новичку | не портируется, адрес отдаёт 404; судьба страницы — [#117](https://github.com/joinrpg/kogda-igra/issues/117) | `ServicePagesTests.NoviceGuideIsPublic` |
| `/about`, `/404` и другие страницы без `/` на конце | Apache отвечает 301 на адрес с `/` | страница открывается сразу | нет |
| `/game/thanks/`, `/edit/already/` (с `/` на конце) | пустая страница: текст ищется по точному адресу | тот же текст, что и без `/` | нет |
| Старые домены (`www.`, `kogda-igra.spb.ru`, `kogda-igra.msk.ru`) | 301 на `http://kogda-igra.ru/…` | 301 на `https://`; http-запрос до этого получает общий редирект на https того же домена, поэтому старым доменам нужен сертификат | `LegacyUrlTests` схему не закрепляет |
| POST на обычную страницу | метод не проверяется, страница открывается | 400; формы получают свои POST-обработчики вместе с разделами | нет |
| `/lenta/ip/<IPv6>` | 404: правило `.htaccess` пропускает только цифры и точки, хотя сама лента на такой адрес ссылается | лента открывается | нет |
| Регистр букв в адресах календаря | `/MSK/` — 404, `/best/MSK/` и `?region_name=MSK` — все регионы | регистр не важен | нет |
| `?region=1` (псевдорегион «Все игры») в календаре и в `/data/export/excel/` | пустая таблица: игр с таким регионом нет | все регионы, как и у любого незнакомого номера | нет |
| `/robots.txt` | свой файл с `Sitemap` и `Host` | отдаёт `JoinRpg.Common.WebInfrastructure`: `Disallow: /find/` сохранён, `Sitemap` и `Host` он не умеет. Сам `/sitemap.txt` на месте, но в нём только 2008–2010 годы | нет |

## Макет

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| Годы в меню и в `/archive/` | из `ki_years_cache` | из дат игр, с кешем в памяти на 5 минут ([вопрос 41](domain-model-questions.md)) | нет |
| Учётка с пустым именем | меню как у гостя: ни «Выйти», ни имени, есть кнопка входа | ошибка чтения: войти в такую учётку нельзя, а если имя стёрли у вошедшего, вместо страниц с меню он видит страницу ошибки. Лента такой учётки (`/lenta/user/<id>`) — тоже ошибка | `UserRepositoryTests.AccountWithoutNameIsError` |
| Яндекс.Метрика | номер счётчика в коде, стоит везде | включается настройкой `Site:YandexMetrikaId`, по умолчанию выключена | нет |
| Скрипт VK `openapi.js` | на каждой странице | нужен только виджетам страницы игры, подключается там, и только с настройкой `Site:VkAppId` | нет |

## Таблица игр

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| Счётчик фото в ячейке статуса | «3 фототчета» — опечатка | «3 фотоотчета» | `CalendarGridTests.StatusCellCountsReviewsAndPhotos` закрепляет только начало слова |
| Контакт в Telegram на `/best/…` | не показан: `BestCalendar` — старая копия `Calendar::write_entry` | показан, таблица одна на весь сайт | нет |
| Подсказка у значка сайта | адрес, как его ввёл редактор (`www.example.com`) | готовая ссылка, с `http://` | нет |
| «Самая популярная игра» | может назвать и скрытую редактором игру | скрытая пропускается | нет |
| «Список МГ» | есть группы игр, скрытых редактором, и пустая строка | ни того, ни другого | нет |
| `/data/export/excel/`: столбцы | девять столбцов данных под восемью заголовками: у почты заголовка нет, и «Мастерская группа» стоит над почтой; у редактора в конце ещё один пустой заголовок | заголовок «Email» на месте | нет |
| `/data/export/excel/` без года | пустая таблица `Все игры 0.xls` | текущий год, как на главной; год не числом — 404 | нет |
| `/stat/`: годы | из `ki_years_cache`; год, где есть только конвенты, роняет страницу делением на ноль | из дат игр; процент отмен в таком году — 0 | нет |
| Оглавление месяцев | месяц, где все игры скрыты редактором, — ссылка в никуда | такого месяца в оглавлении нет | нет |

## Страница игры

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| Кнопка «Нравится» ВКонтакте | после нажатия обновляет `vk_likes` в базе | счётчик в базе не обновляет: запись — во второй фазе ([#95](https://github.com/joinrpg/kogda-igra-net/issues/95)) | нет |
| Виджет группы ВКонтакте | не показывается: `groups.getById` без токена отвечает «Access denied» | виджета нет, на группу ведёт значок у названия | нет |
| Адреса плееров YouTube и Vimeo | `http://` — на https-странице браузер их не открывает | `https://` | `PhotoAndHelpTests.YouTubeLinkIsRenderedAsVideoNotPhoto` схему не закрепляет |
| Ссылка рецензии, фото или предложенного анонса не на `http(s)` | выводится как есть, в том числе `javascript:` и `mailto:` | просто текст | нет |
| Ленты `/lenta/*`: сообщение, название игры и полигона | выводятся без экранирования | экранируются | нет |
| Редактор открывает удалённую игру или игру на модерации | обрывок страницы: меню уже выведено, и `Location` не уходит | 302 на форму редактора | `ModerationAccessTests.OnlyVisitorSeesWhyGameIsNotShown`; сам переход — `ModeratorSeesGameAwaitingModeration` после [#93](https://github.com/joinrpg/kogda-igra-net/issues/93) |

## Поиск

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| `/api/search-suggest/`: формат | JSON склеен из строк и отдаётся как `text/html`: кавычка в запросе или названии его ломает, а разметка из запроса исполняется в браузере | правильный JSON с типом `application/x-suggestions+json` | `SearchSuggestApiTests.EchoesTermBackWithoutEscaping` закрепляет только PHP, экранирование в порте тестом не закрыто |
| `/api/search-suggest/`: скрытые редактором игры | подсказываются | не подсказываются | `SuggestionsSkipHiddenGames` |
| Поиск по скрытой почте мастеров (`hide_email`) | игра находится по подстроке почты, и адрес можно подобрать по буквам | по скрытой почте ищет только редакторам: они её и так видят | `SearchFindsVisibleEmailButNotHiddenOne`, `EditorFindsGameByHiddenEmail` |
| HTML-теги в запросе (`дракон<i>`) | вырезаются до поиска (`strip_tags`) | ищутся как текст | нет |
| `%`, `_` и `\` в запросе (поиск, подсказки, поиск дубликатов по названию) | спецсимволы шаблона `ILIKE`: `_` находит все игры | обычные символы | `PatternCharactersInSearchAreLiteral` |
| `/find/a%2Fb` (косая черта в запросе) | 404 от Apache | поиск по «a/b» | нет |

## JSON API

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| `/api/game/<id>` слитой записи | `{}` — запись без дат не находится, хотя описание API обещает перенаправление | `{"id":…, "redirect_id":"…"}`, как в описании и в `/api/changed/` | `GameApiTests.MergedGameIsNotFound` |
| `time` у игр с длительностью 0 ([#161](https://github.com/joinrpg/kogda-igra/issues/161)) | `0`; пакет `KogdaIgraClient` такую игру отбрасывает, и joinrpg.ru помечает её удалённой | `1` — игра однодневная, joinrpg.ru при следующем обновлении увидит её обычной | нет |
| `uri` и соцсети | как в базе, с лишними пробелами; пустая соцсеть — `null` или `""` | без пробелов по краям; пустая соцсеть — всегда `null` | нет |
| `email`, непохожая на почту | как в базе | `""` | нет |
| `/api/game/` | 403 от Apache | 404 | нет |

## Безопасность

| Где | PHP | Порт | Тесты |
|---|---|---|---|
| Почта в профиле `/user/<имя>` | видна любому посетителю | видна самому пользователю и администраторам пользователей ([#73](https://github.com/joinrpg/kogda-igra/issues/73)). Аватар для остальных — картинка по умолчанию: адрес Gravatar — это MD5 почты. **Не закрыто:** у вошедших через joinrpg.ru почта — это и есть имя учётки, и как имя она видна всем: в адресе и заголовке профиля и у рецензий и фото | `UserProfileTests.ProfileShowsEmailToAnonymousVisitor`, `UserProfileTests.PortHidesEmailAndItsHashFromOthers`, `ViewerTests` |
| Новая почта на `/edit/users/` и почта в `/edit/users/by-email/` | любой текст | только адрес почты; иначе сообщение об ошибке, а в `by-email` — редирект на `/` | нет |
| Поиск учётки по почте при входе (`get_user_by_email`) | адрес подставляется в `ILIKE` как шаблон: `_` подходит к любому символу, и можно войти в чужую учётку | адрес сравнивается целиком, без учёта регистра | `UserRepositoryTests.UnderscoreInEmailIsNotWildcard` |
| Одна почта у двух учёток | вход в первую попавшуюся | ошибка; данные чистятся в [#161](https://github.com/joinrpg/kogda-igra/issues/161) | `UserRepositoryTests.SignInWithSharedEmailIsError` |
| Вход с почтой, не подтверждённой на joinrpg.ru | пускает: `email_verified` не проверяется, и чужой адрес открывает чужую учётку | не пускает, показывает «Не удалось войти» | `OAuthLoginTests.UnverifiedEmailOpensAccountOnlyInPhp` |
| `/login/joinrpg/` у вошедшего | остаётся в той же учётке; если почты у неё нет — записывает пришедшую с joinrpg.ru | обычный вход: открывает учётку с этой почтой. Учётку без почты так не дополнить, но и войти в неё на порте нельзя | нет |
| Адрес возврата с id.joinrpg.ru | `/login/joinrpg/` | `/signin-joinrpg`, зашит в `JoinRpg.Common.WebInfrastructure`; у клиента на id.joinrpg.ru должны быть разрешены оба. `/login/joinrpg/` по-прежнему начинает вход | `OAuthLoginTests` берёт адрес из запроса |
| Сессия | файл на сервере, выход стирает его | зашифрованная cookie на 30 дней с номером учётки; выход убирает её из браузера, но скопированная раньше cookie действует до истечения срока. Права читаются из базы на каждый запрос | нет |
| Сохранение фото (`/edit/photo/`, действие `save`) | право на само фото не проверяется: доверенный фотограф может переписать чужое | проверяется, как и при открытии формы | `PhotoEditingTests.TrustedPhotographerCanOverwriteSomeoneElsesPhoto` |
| «Выбор модератора» у фото | принимается от любого, кто может сохранять | от доверенного фотографа не принимается | нет |
| Теги в ссылке, авторе и комментарии фото и рецензий | вырезаются при записи (`strip_tags`), а ссылка и автор выводятся без экранирования | пишутся как есть, экранируются при выводе. Если PHP снова откроет эту базу, он выведет их без защиты | нет |
| Привязка автора (`/edit/problems/update-author/`) | меняет данные по GET, то есть по любой ссылке | только POST | `AuthorLinkingTests` |
| Все POST-формы | принимает `application/x-www-form-urlencoded` без защиты от CSRF | antiforgery-токен — **отдельным шагом** после «1=1» (ADR 0003, раздел 6) | `EditGameTests`, `AddGameApiTests`, `ReviewEditingTests` — правятся вместе с включением |

## Доменные правила

| Правило | PHP | Порт | Решение |
|---|---|---|---|
| Событие «Изменено описание игры» (`do_game_update`) | соцсети сравниваются уже в SQL-кавычках, пустое число игроков — строкой `'NULL'`; у игры с любой соцсетью или без числа игроков событие пишется при каждом сохранении | `Game.IsDescriptionChanged` сравнивает значения честно | [вопрос 14](domain-model-questions.md) |
| Даты при слиянии (`do_game_merge`) | из-за `$order = 1;` даты дубликата встают сразу после текущей в обратном порядке | `GameSchedule.Absorb`: история по убыванию даты начала | [#154](https://github.com/joinrpg/kogda-igra/issues/154), вопрос 17 |
| Счётчики при слиянии | `review_count`/`photo_count` не пересчитываются | `IGameRepository.SaveMerge` пересчитывает у обеих игр | [#154](https://github.com/joinrpg/kogda-igra/issues/154), вопрос 18 |
| Удаление последней даты (`do_deletedate`) | разрешено; игра пропадает со всего сайта, включая формы редактора | `GameSchedule.Remove` запрещает | [#156](https://github.com/joinrpg/kogda-igra/issues/156), вопрос 23 |
| Редирект слитой игры (`game/index.php`) | не срабатывает: у слитой записи нет дат, `get_game_by_id` её не находит | `GameLookup<T>.Redirect` ищется без дат | [#163](https://github.com/joinrpg/kogda-igra/issues/163), вопрос 6 |
| Слитая игра в списке удалённых (`/edit/deleted-games/`) | дат нет: `GameDate` из `begin = NULL` — срок около 01.01.1970, статус «OK» превращается в «Прошла?» | строка без даты (`GameRow.Date = null`), статус как есть | вопрос 44 |
| Сохранение формы слитой игры (`do_game_update`) | `deleted_flag = 0` и событие «Игра восстановлена», редирект остаётся (сейчас недостижимо: форма слитой игры не открывается) | слитая запись — не `Game`, состояние невыразимо | [#157](https://github.com/joinrpg/kogda-igra/issues/157), вопрос 24 |
| Длительность `time = 0` (875 дат в проде) или `NULL` | `0` — конец игры на день раньше начала; `NULL` — `begin + time` пуст, игра не попадает в очередь «прошедшие» | Dal читает как однодневную игру | [#161](https://github.com/joinrpg/kogda-igra/issues/161), вопрос 6 |
| «Игра прошла» (`GameDate::is_passed`, очередь `passed`) | календарь и страница игры — с полуночи последнего дня, очередь — со следующего | одно правило `DateRange.HasEnded`: со следующего дня после окончания | [#158](https://github.com/joinrpg/kogda-igra/issues/158), вопрос 20 |
| Пересечения дат (`get_intersections`) | сравнение с `begin + time` — днём после окончания | `DateRange.Overlaps`: только общие дни | [#158](https://github.com/joinrpg/kogda-igra/issues/158), вопрос 19 |
| Ссылка allrpg в предложении игры (`add_uri`) | распознаётся только `http://` | любая схема или без неё, разбор как URL | [#159](https://github.com/joinrpg/kogda-igra/issues/159), вопрос 27 |
| YouTube в фотоотчётах (`media.php`) | только `watch?v=`, id — весь хвост строки; `youtu.be` — как фото | `watch?v=`, `youtu.be/`, `embed/`, `shorts/`; без id — просто ссылка | [#160](https://github.com/joinrpg/kogda-igra/issues/160), вопрос 28 |
| Очередь «нет почты» (`get_noemail_games`) | `LENGTH(email) = 0`: `NULL`, пробелы и невалидный адрес в очередь не попадают | `Email is null`: туда же попадают `NULL`, пробелы и невалидная почта (до чистки в #161 Dal читает её как `null`) — у такой игры почты для писем действительно нет | вопрос 9 |
| Игра без записей журнала (`_get_games`) | `INNER JOIN` с `MAX(ki_updates.update_date)`: игра не показывается ни в одном списке и на своей странице | Dal журнал не требует, `GameStats.LastUpdated = null` | `GameLookup<T>` (ADR 0004) |
| Блок «новые игры за неделю» (`get_new_games_for_week`) | функция мертва: её никто не вызывает, а SQL написан под MySQL (`INTERVAL 7 DAY`, неоднозначный `update_date`) и на Postgres падает | `GameListQuery.NewThisWeek` — по замыслу функции, каждая игра один раз | `NewThisWeekShowsRecentlyAddedFutureGames` |
| Полигон «Неизвестен» (`polygon = 0`, значение по умолчанию) без строки в `ki_polygons` | `INNER JOIN ki_polygons`: игра не показывается нигде | `Polygon.Unknown` подставляется сам, игра видна и стоит в очереди «нет полигона» | [dal.md](dal.md); `GameOnUnknownPolygonIsNotLost`, `UnknownPolygonIsAlwaysThere` |
| Полигон «Неизвестен», чья строка есть | вид и регион — из строки (`meta_polygon`, `sub_region_id`) | всегда заглушка без региона, игры на нём всегда в очереди «нет полигона»; в проде строка 0 — мета-полигон (вопрос 11), так что выдача совпадает | [dal.md](dal.md) |
| Пустой `ki_games.polygon` (`NULL`) | `INNER JOIN ki_polygons` отбрасывает игру | читается как «Неизвестен» (в схеме `DEFAULT 0`, PHP пишет `intval` — на практике не встречается) | [dal.md](dal.md) |
| Игра по событию allrpg.info (`get_game_by_allrpg_id`) | первая строка среди всех дат всех игр с этим id (`begin DESC`, `NULL` первыми — слитая запись), игра на модерации отсекается уже после выбора | текущая дата опубликованной или удалённой игры; игры на модерации отсекаются до выбора | `IGameRepository.FindByAllrpgEvent` |
| Тема форума rpg.ru у новой рецензии (`add_review`) | поля в форме нет, но присланный в POST `topic_id` записывается | присланное значение игнорируется, новая рецензия — всегда ссылка; старые темы показываются ссылкой на форум | вопрос 37 |
| Автор по имени без учётки (`get_user_id_from_name`) | заводит учётку-заглушку без почты: и для автора рецензии/фото из поля «ЖЖ», и при привязке текстового автора (`update_author_to_user`) | заглушек не заводит: неизвестный автор — текстовый `AuthorName`, `LinkAuthor` — только к существующей учётке | вопрос 38; `ReviewEditingTests.ReviewWithLiveJournalAuthorCreatesUser` — `[PhpOnly]` |
| Проверка фото и рецензий при сохранении | принимаются без автора, без ссылки, любой длины и для несуществующей игры | автор и ссылка обязательны, длина ограничена (400); без игры — редирект на `/` (фото) или 404 (рецензии) | нет |
| Игра у сохранённого фото | `game_id` берётся из POST, фото можно перенести в другую игру | игра не меняется | нет |
| Письмо о сохранении фото (`PhotoUpdatedEmail`) | уходит на адрес самого сайта: получатель не задан | не отправляется | нет |
| Имя в журнале привязки автора (тип 18) | вместе с кавычками SQL: `'Автор'` | без кавычек | `AuthorLinkingTests.ReviewsAndPhotosOfAuthorAreLinkedToUser` |
| Название игры (`do_game_update`) | сервер не проверяет (только `required`/`maxlength` в HTML) | `GameInput.ParseDescription`: не пустое, не длиннее 100 | вопрос 35 |
| Сайт игры (`do_game_update`) | сервер не проверяет | `GameInput.ParseDescription`: `http`/`https`-адрес с доменным именем, схему можно не писать; неизменённый старый сайт не проверяется | вопрос 34 |
