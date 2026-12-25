-- Тестовые игры для compat-тестов.
--
-- Данные придуманы, а не взяты из дампа: в реальных таблицах лежат адреса почты
-- организаторов (в том числе скрытые флагом hide_email), их нельзя коммитить.
--
-- Состав набора продиктован тем, как PHP отбирает игры (appcode/logic/gamebase.php,
-- функция _get_games): почти все связи там INNER JOIN, поэтому игра без строки
-- в ki_polygons / ki_sub_regions / ki_game_types / ki_status / ki_updates
-- не покажется нигде. Особенно легко забыть ki_updates.
--
-- Идентификаторы взяты с большим отрывом (9xx), чтобы не столкнуться со справочниками.

-- Полигон. Субрегион 3 (Москва) и тип игры 1 (Полевая) уже есть в справочниках.
INSERT INTO ki_polygons (polygon_id, polygon_name, sub_region_id, meta_polygon, deleted_flag)
VALUES (900, 'Тестовый полигон', 3, 0, 0),
       (901, 'Полигон под Петербургом', 1, 0, 0);

-- Обычная активная игра.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (901, 'Тестовая игра про дракона', 'https://example.com/dragon', 1, 900,
        'МГ Тестовая', 'dragon@example.com', 0, 0, 'примечаниепроболото', 3, 0, 0, 120, 0, 0, 0, 12345);

-- Удалённая игра: deleted_flag = 1.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes)
VALUES (902, 'Удалённая тестовая игра', '', 1, 900, '', '', 0, 0, '', 3, 1, 0, NULL, 0, 0, 0);

-- Игра на модерации: deleted_flag = -1 (добавлена пользователем, ещё не одобрена).
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes)
VALUES (903, 'Игра на модерации', '', 1, 900, '', '', 0, 0, '', 3, -1, 0, NULL, 0, 0, 0);

-- Игра со скрытой почтой: hide_email = 1. Анонимному пользователю PHP не отдаёт
-- адрес вообще (calendar.php: при hide_email и !check_username возвращается пустая строка).
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes)
VALUES (904, 'Игра со скрытой почтой', '', 1, 900, 'МГ Скрытная', 'secret@example.com',
        0, 0, '', 3, 0, 1, NULL, 0, 0, 0);

-- Игра в другом регионе: субрегион 1 (Санкт-Петербург) относится к региону 2,
-- тогда как остальные тестовые игры — к региону 3 (Москва). Нужна, чтобы проверять
-- фильтр по регионам: /spb/ против /msk/.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes)
VALUES (905, 'Петербургская тестовая игра', '', 1, 901, 'МГ Невская', 'spb@example.com',
        0, 0, '', 1, 0, 0, 50, 0, 0, 0);

-- Даты. "order" = 0 — текущая дата игры; "time" — длительность В ДНЯХ, считая с единицы
-- (calendar.php: days = time - 1). hidden_flag = 1 убрал бы дату из выдачи совсем.
-- Год подставляется харнессом: PHP берёт текущий год из date() в зоне Europe/Moscow.
INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9001, 901, make_date(:year, 7, 15), 3, 0, 0),
       -- Перенесённая старая дата той же игры: order > 0, показывается как «Перенесена!».
       (9002, 901, make_date(:year, 5, 1), 2, 0, 1),
       (9003, 902, make_date(:year, 7, 20), 1, 0, 0),
       (9004, 903, make_date(:year, 7, 25), 1, 0, 0),
       (9005, 904, make_date(:year, 8, 10), 1, 0, 0),
       (9006, 905, make_date(:year, 9, 5), 2, 0, 0);

-- ki_updates присоединяется через INNER JOIN (MAX(update_date) по игре).
-- Без строки здесь игра не появится ни на одной странице.
-- Даты якорим к NOW() - INTERVAL '4 months', а не к :year: с ноября по декабрь
-- :year — уже следующий год, и дата из него оказывается в будущем. Якорь
-- держится вне всех «свежих» окон: ленты берут три месяца
-- (appcode/logic/updates.php), граница changed.php — 36 часов, блок «новые
-- игры недели» — 7 дней.
INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9101, 901, NOW() - INTERVAL '4 months', 1, 0),
       (9102, 902, NOW() - INTERVAL '4 months', 1, 0),
       (9103, 903, NOW() - INTERVAL '4 months', 1, 0),
       (9104, 904, NOW() - INTERVAL '4 months', 1, 0),
       (9105, 905, NOW() - INTERVAL '4 months', 1, 0);

-- Пользователь-модератор для тестов раздела /edit/.
-- Вход в PHP-версии идёт через OAuth JoinRPG, который в тестах намеренно заглушён
-- отсутствием ключей. Но сама авторизация опирается только на $_SESSION['user_id']
-- (appcode/user_funcs.php), а права — на таблицы privs/user_privs. Поэтому харнесс
-- подкладывает готовую сессию, а не проходит OAuth: PHP-код при этом не меняется.
INSERT INTO users (user_id, username, email, lastvisit, create_date, editor_flag)
VALUES (9900, 'testmoderator', 'moderator@example.com', NOW(), CURRENT_DATE, 1);

-- pid = 4 — это EDIT_GAMES, «Редактор календаря» (справочник privs).
INSERT INTO user_privs (uid, pid) VALUES (9900, 4);

-- Свежие записи журнала для лент изменений.
-- Ленты отбирают обновления за последние три месяца ((NOW() - INTERVAL '3 MONTHS')
-- < update_date, appcode/logic/updates.php), поэтому даты выше, четырёхмесячной
-- давности, в них не попадают — нужны заведомо недавние.
--
-- Тип 2 — «Изменено описание игры».
INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id, ip_address)
VALUES
  -- Правка модератора: видна в его личной ленте и НЕ видна в «Патруле»,
  -- который показывает чужие изменения.
  (9201, 901, NOW() - INTERVAL '1 day', 2, 9900, NULL),
  -- Анонимная правка с адресом: попадает и в «Патруль», и в ленту по IP.
  (9202, 905, NOW() - INTERVAL '2 days', 2, 0, '203.0.113.7');

-- Игры для очередей модерации /edit/problems/*.
-- Условия очередей — appcode/logic/problems.php.

-- Полигон-заглушка: meta_polygon = 1 означает «полигон толком не указан»,
-- на этом и держится очередь «Нет полигона».
INSERT INTO ki_polygons (polygon_id, polygon_name, sub_region_id, meta_polygon, deleted_flag)
VALUES (902, 'Полигон не указан', 3, 1, 0);

-- Пустой email (LENGTH(email) = 0) — очередь «Нет e-mail».
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (906, 'Игра без почты', '', 1, 900, 'МГ Безмолвная', '', 0, 0, '', 3, 0, 0, 30, 0, 0, 0, 20001);

-- Статус 2 («???») имеет problem_status = 1 — очередь «Прошедшие?».
-- Полигон 902 с meta_polygon = 1 — заодно очередь «Нет полигона».
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (907, 'Игра с неясным статусом', '', 1, 902, 'МГ Туманная', 'foggy@example.com',
        0, 2, '', 3, 0, 0, 40, 0, 0, 0, 20002);

INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9007, 906, make_date(:year, 6, 1), 1, 0, 0),
       (9008, 907, make_date(:year, 6, 10), 1, 0, 0);

INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9106, 906, NOW() - INTERVAL '4 months', 1, 0),
       (9107, 907, NOW() - INTERVAL '4 months', 1, 0);

-- Ещё одна игра без почты, но с датой заведомо в прошлом — она нужна очередям
-- с суффиксом -future, которые добавляют условие kgd.begin > NOW(): у 906 дата
-- намеренно в :year (игра видна календарю и /best/ текущего года), и в зависимости
-- от месяца прогона она сама оказывается будущей. Дату этой игры якорим к NOW(),
-- чтобы «прошлость» не зависела от календаря.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (914, 'Прошедшая игра без почты', '', 1, 900, 'МГ Прошедшая', '',
        0, 0, '', 3, 0, 0, 35, 0, 0, 0, 20009);

INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9015, 914, NOW() - INTERVAL '1 month', 1, 0, 0);

INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9114, 914, NOW() - INTERVAL '4 months', 1, 0);

-- Две игры для очереди «Прошедшие?». Она отбирает игры со статусом, у которого
-- future_only_status = 1 (это статус 0 «OK»), чья дата уже прошла: смысл очереди —
-- «стоит OK, а игра давно прошла, обновите статус».
--
-- Даты нарочно вынесены в соседние годы, а не в текущий: иначе результат зависел бы
-- от того, в каком месяце запускают тесты. На календарь текущего года эти игры
-- не влияют — он фильтрует по году.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (908, 'Игра, которая заведомо прошла', '', 1, 900, 'МГ Прошлая', 'past@example.com',
        0, 0, '', 3, 0, 0, 25, 0, 0, 0, 20003),
       (909, 'Игра, которая заведомо впереди', '', 1, 900, 'МГ Будущая', 'future@example.com',
        0, 0, '', 3, 0, 0, 25, 0, 0, 0, 20004);

INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9009, 908, make_date(:year - 1, 6, 1), 1, 0, 0),
       (9010, 909, make_date(:year + 1, 6, 1), 1, 0, 0);

INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9108, 908, NOW() - INTERVAL '4 months', 1, 0),
       (9109, 909, NOW() - INTERVAL '4 months', 1, 0);

-- Две игры с одинаковым названием — очередь «Слияние» ищет именно дубли имён
-- (GROUP BY name HAVING COUNT(id) > 1), см. get_merge_candidates.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (910, 'Игра-двойник', '', 1, 900, 'МГ Первая', 'first@example.com',
        0, 0, '', 3, 0, 0, 10, 0, 0, 0, 20005),
       (911, 'Игра-двойник', '', 1, 900, 'МГ Вторая', 'second@example.com',
        0, 0, '', 3, 0, 0, 10, 0, 0, 0, 20006),
-- Пустая почта у игры в будущем: очереди с суффиксом -future добавляют
-- условие kgd.begin > NOW(). Год взят следующий, чтобы результат не зависел
-- от месяца прогона.
       (912, 'Грядущая игра без адреса', '', 1, 900, 'МГ Грядущая', '',
        0, 0, '', 3, 0, 0, 15, 0, 0, 0, 20007);

INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9011, 910, make_date(:year, 4, 5), 1, 0, 0),
       (9012, 911, make_date(:year, 4, 6), 1, 0, 0),
       (9013, 912, make_date(:year + 1, 4, 7), 1, 0, 0);

INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9110, 910, NOW() - INTERVAL '4 months', 1, 0),
       (9111, 911, NOW() - INTERVAL '4 months', 1, 0),
       (9112, 912, NOW() - INTERVAL '4 months', 1, 0);

-- Администратор пользователей. Права в проекте разделены: раздел /edit/users/
-- закрыт правом USERS_CONTROL (pid = 2), а не EDIT_GAMES (pid = 4), поэтому
-- модератора календаря туда не пускают.
INSERT INTO users (user_id, username, email, lastvisit, create_date, editor_flag)
VALUES (9901, 'testadmin', 'admin@example.com', NOW(), CURRENT_DATE, 1),
       -- Ещё один пользователь без прав: на нём проверяются выдача и отзыв привилегий.
       (9902, 'testplain', 'plain@example.com', NOW(), CURRENT_DATE, 0);

INSERT INTO user_privs (uid, pid) VALUES (9901, 2);

-- Редактор полигонов: раздел /edit/polygons/ закрыт правом EDIT_POLYGONS (pid = 5),
-- то есть третьим, отличным и от EDIT_GAMES, и от USERS_CONTROL.
INSERT INTO users (user_id, username, email, lastvisit, create_date, editor_flag)
VALUES (9903, 'testpolygons', 'polygons@example.com', NOW(), CURRENT_DATE, 1);

INSERT INTO user_privs (uid, pid) VALUES (9903, 5);

-- Полигон, на котором не стоит ни одной игры: только такие разрешено удалять
-- (кнопка удаления рисуется, когда COUNT(kg.id) = 0).
INSERT INTO ki_polygons (polygon_id, polygon_name, sub_region_id, meta_polygon, deleted_flag)
VALUES (903, 'Пустующий полигон', 3, 0, 0);

-- Игра с отзывами. Заведена отдельно, чтобы не менять выдачу для остальных тестов:
-- _get_games подмешивает столбцы ki_review через SELECT krev.*, и у игры с отзывом
-- часть полей приезжает из отзыва, а не из игры.
--
-- review_count — денормализованный счётчик: именно по нему отбирается раздел
-- /reviews/, а не по наличию строк в ki_review.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (913, 'Игра с отзывами', '', 1, 900, 'МГ Отзывчивая', 'reviews@example.com',
        0, 0, '', 3, 0, 0, 60, 2, 0, 0, 20008);

INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9014, 913, make_date(:year, 3, 15), 2, 0, 0);

INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9113, 913, NOW() - INTERVAL '4 months', 1, 0);

-- Отзывы. show_review_flag = 1 — виден всем; 0 — скрыт, его показывают только
-- в форме редактирования игры.
--
-- Ссылка собирается по-разному: если topic_id > 0, это тема на forum.rpg.ru,
-- и review_uri игнорируется; иначе берётся review_uri как есть (review.php).
INSERT INTO ki_review (review_id, game_id, author_name, topic_id, review_uri,
                       show_review_flag, author_id)
VALUES (9501, 913, 'Автор Видимого', 0, 'https://example.com/отзыв', 1, 0),
       (9502, 913, 'Автор Скрытого', 0, 'https://example.com/скрытый', 0, 0),
       (9503, 913, 'Автор С Форума', 777, NULL, 1, 0);

-- Лайки ВКонтакте для блока «Самая популярная игра» (appcode/best_calendar.php).
-- Отбор: vk_likes > 0, порядок по убыванию, не более десяти.
--
-- Лайки намеренно не у игры 901: на главной блок выводит ссылку с названием,
-- и тесты, считающие вхождения имени активной игры, начали бы видеть лишнее.
--
-- 905 в регионе 2 (Петербург), 913 и 906 — в регионе 3 (Москва): так проверяется
-- и общий список, и региональный, и порядок сортировки.
UPDATE ki_games SET vk_likes = 50 WHERE id = 905;
UPDATE ki_games SET vk_likes = 42 WHERE id = 913;
UPDATE ki_games SET vk_likes = 17 WHERE id = 906;

-- Фото. Раздел /photo/ отбирает игры по счётчику photo_count > 0, как /reviews/
-- по review_count. Сами превью отдаются по несуществующему адресу
-- (joinrpg/kogda-igra#75), но список игр при этом работает.
UPDATE ki_games SET photo_count = 3 WHERE id = 913;

INSERT INTO ki_photo (photo_id, game_id, photo_author, photo_uri, author_id,
                      photo_comment, photo_good_flag)
VALUES (9601, 913, 'Фотограф Тестовый', 'https://example.com/фото', NULL, 'Снято на закате', 1),
       -- Ссылка на YouTube распознаётся как видео, а не как фото (media.php).
       (9602, 913, 'Видеограф Тестовый', 'http://www.youtube.com/watch?v=TESTVIDEO', NULL, '', 0),
       -- Фото с автором-пользователем: author_id заполняется только когда при
       -- добавлении указали имя в ЖЖ (logic/photo.php). Без него там остаётся NULL,
       -- как у двух фото выше, и это обычный случай, а не редкость.
       (9603, 913, NULL, 'https://example.com/фото-от-юзера', 9900, '', 0);

-- Фотомодератор: раздел /edit/photo/ закрыт правом PHOTO (pid = 6) либо
-- PHOTO_SELF (pid = 7) — это четвёртое и пятое независимые права.
INSERT INTO users (user_id, username, email, lastvisit, create_date, editor_flag)
VALUES (9904, 'testphoto', 'photo@example.com', NOW(), CURRENT_DATE, 1);

INSERT INTO user_privs (uid, pid) VALUES (9904, 6);

-- Скрытая игра (show_flags = 1): в календаре её видят только редакторы.
-- Статус «Прошла» и заполненные поля — чтобы не попадать в очереди проблем.
-- Обе игры ниже стоят в прошлом году, чтобы не менять календарь текущего.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id)
VALUES (915, 'Скрытая от посторонних игра', '', 1, 900, 'МГ Тайная', 'secret@example.com',
        1, 1, '', 3, 0, 0, 20, 0, 0, 0, 20010);

-- Отменённый конвент (type = 5) через Новый год: все виды ссылок, сайт без схемы
-- и с лишними пробелами, спецсимволы HTML в названии.
INSERT INTO ki_games (id, name, uri, type, polygon, mg, email, show_flags, status,
                      comment, sub_region_id, deleted_flag, hide_email, players_count,
                      review_count, photo_count, vk_likes, allrpg_info_id,
                      vk_club, lj_comm, fb_comm, telegram_channel, telegram_contact)
VALUES (916, 'Конвент <Зимний> & Ко', ' www.example.com/con ', 5, 900, 'МГ Конвентная', '',
        0, 5, '', 3, 0, 0, NULL, 0, 0, 0, 20011,
        ' testcon ', 'testconlj', 'testconfb', 'testcontg', 'testconmaster');

INSERT INTO ki_game_date (game_date_id, game_id, "begin", "time", hidden_flag, "order")
VALUES (9016, 915, make_date(:year - 1, 2, 1), 1, 0, 0),
       (9017, 916, make_date(:year - 1, 12, 30), 4, 0, 0);

INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
VALUES (9115, 915, NOW() - INTERVAL '4 months', 1, 0),
       (9116, 916, NOW() - INTERVAL '4 months', 1, 0);

-- По одной записи журнала каждого вида — для строк лент /lenta/* (show_updates.php).
-- Давность 20 дней: в ленты (три месяца) попадают, а в changed.php (36 часов) — нет.
-- resolved = 1: в очередь предложений эти ссылки не попадают.
INSERT INTO ki_add_uri (add_uri_id, uri, allrpg_info_id, resolved)
VALUES (9701, 'example.com/анонс?to=https://example.org/', NULL, 1),
       (9702, NULL, 20777, 1);

INSERT INTO ki_updates (ki_update_id, update_date, ki_update_type_id, user_id, ip_address,
                        game_id, polygon_id, review_id, photo_id, updated_user_id, add_uri_id, msg)
VALUES
  -- 2-е число прошлого месяца, 1:05 по Москве (в UTC это ещё 1-е) — проверка формата и зоны.
  (9203, (date_trunc('month', NOW() AT TIME ZONE 'Europe/Moscow') - INTERVAL '1 month'
          + INTERVAL '1 day 1 hour 5 minutes') AT TIME ZONE 'Europe/Moscow',
   11, 9900, NULL, NULL, 900, NULL, NULL, NULL, NULL, ''),
  (9204, NOW() - INTERVAL '20 days', 13, 9901, NULL, 913, NULL, 9501, NULL, NULL, NULL, ''),
  (9205, NOW() - INTERVAL '20 days', 15, 9901, NULL, 913, NULL, NULL, 9601, NULL, NULL, 'Фотограф/https://example.com/фото'),
  (9206, NOW() - INTERVAL '20 days', 18, 9900, NULL, NULL, NULL, NULL, NULL, 9902, NULL, 'Текстовый Автор'),
  (9207, NOW() - INTERVAL '20 days', 19, 0, '203.0.113.8', NULL, NULL, NULL, NULL, NULL, 9701, ''),
  (9208, NOW() - INTERVAL '20 days', 19, 0, '203.0.113.8', NULL, NULL, NULL, NULL, NULL, 9702, '');

-- Кэш годов: на список игр не влияет, но без него пустует навигация по годам
-- (top_menu.php: write_years_list). Заполняется тем же запросом, что и
-- internal_do_update_year_index() в gamebase.php, поэтому стоит после всех игр.
DELETE FROM ki_years_cache;
INSERT INTO ki_years_cache (year, region_id)
SELECT DISTINCT date_part('year', kgd."begin"), ksr.region_id
FROM ki_games kg
INNER JOIN ki_game_date kgd ON kgd.game_id = kg.id
INNER JOIN ki_sub_regions ksr ON ksr.sub_region_id = kg.sub_region_id
WHERE kg.deleted_flag = 0;
