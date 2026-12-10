-- Уточнения по результатам domain-model-questions.sql (вопросы 6 и 9).
--
-- Только чтение. Каждый результат подписан столбцом q — удобно в DBeaver, где \echo не работает.
-- Почта наружу не выводится: только счётчики и форма строки (буквы и цифры заменены на x/9).

BEGIN TRANSACTION READ ONLY;

-- 6a. Даты с time < 1 или NULL: какие значения, у каких игр, каких лет.
SELECT '6a' AS q,
       CASE WHEN d."time" IS NULL THEN 'NULL' ELSE d."time"::text END AS time_value,
       g.deleted_flag,
       count(*)                       AS dates,
       count(DISTINCT d.game_id)      AS games,
       count(*) FILTER (WHERE d."order" = 0) AS current_dates,
       min(d.begin)                   AS earliest,
       max(d.begin)                   AS latest
FROM ki_game_date d
LEFT JOIN ki_games g ON g.id = d.game_id
WHERE d."time" IS NULL OR d."time" < 1
GROUP BY 2, 3
ORDER BY 2, 3;

-- 6b. Игры совсем без дат: состояние и давность.
SELECT '6b' AS q,
       g.deleted_flag,
       count(*)                                             AS games,
       count(*) FILTER (WHERE g.redirect_id IS NOT NULL)    AS merged,
       min(g.id)                                            AS min_id,
       max(g.id)                                            AS max_id,
       max(u.last_update)                                   AS last_update
FROM ki_games g
LEFT JOIN ki_game_date d ON d.game_id = g.id
LEFT JOIN (SELECT game_id, max(update_date) AS last_update FROM ki_updates GROUP BY game_id) u ON u.game_id = g.id
WHERE d.game_date_id IS NULL
GROUP BY g.deleted_flag
ORDER BY g.deleted_flag;

-- 6c. Даты без игры: сколько разных game_id и есть ли среди них NULL.
SELECT '6c' AS q,
       count(*)                               AS dates,
       count(DISTINCT d.game_id)              AS distinct_game_ids,
       count(*) FILTER (WHERE d.game_id IS NULL) AS null_game_id,
       min(d.begin)                           AS earliest,
       max(d.begin)                           AS latest
FROM ki_game_date d
LEFT JOIN ki_games g ON g.id = d.game_id
WHERE g.id IS NULL;

-- 9a. ki_games.email с разделителями или несколькими @: форма строки без самих адресов.
SELECT '9a' AS q,
       g.id,
       g.deleted_flag,
       length(g.email) - length(replace(g.email, '@', '')) AS at_count,
       translate(g.email,
                 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-',
                 'xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx9999999999xx') AS shape
FROM ki_games g
WHERE g.email LIKE '% %' OR g.email LIKE '%,%' OR g.email LIKE '%;%' OR g.email LIKE '%@%@%'
ORDER BY g.id;

-- 9b. users.email без @: форма строки.
SELECT '9b' AS q,
       u.user_id,
       translate(u.email,
                 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-',
                 'xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx9999999999xx') AS shape,
       u.lastvisit
FROM users u
WHERE u.email <> '' AND position('@' IN u.email) = 0;

-- 9c. Дубли users.email: сколько у каждой учётки рецензий, фото и записей журнала
-- (какая из дублей живая).
SELECT '9c' AS q,
       dense_rank() OVER (ORDER BY lower(trim(u.email))) AS address_no,
       u.user_id,
       u.lastvisit,
       (SELECT count(*) FROM ki_review r WHERE r.author_id = u.user_id) AS reviews,
       (SELECT count(*) FROM ki_photo p WHERE p.author_id = u.user_id)  AS photos,
       (SELECT count(*) FROM ki_updates k WHERE k.user_id = u.user_id)  AS updates,
       (SELECT count(*) FROM user_privs up WHERE up.uid = u.user_id) AS privileges
FROM users u
WHERE lower(trim(u.email)) IN (
    SELECT lower(trim(email)) FROM users WHERE email <> '' GROUP BY lower(trim(email)) HAVING count(*) > 1)
ORDER BY address_no, u.user_id;

ROLLBACK;
