-- Проверки легаси-данных для вопросов группы B (docs/domain-model-questions.md).
--
-- Только чтение: всё выполняется в READ ONLY-транзакции и откатывается.
-- Запуск против прода:  psql "$KOGDA_PROD" -f db/checks/domain-model-questions.sql
--
-- Почта наружу не выводится: только счётчики и маска вида «abc…».
-- Результат можно приносить в обсуждение целиком.

BEGIN TRANSACTION READ ONLY;

\echo '=== 5. ki_game_date.hidden_flag: сколько строк с каждым значением'
SELECT hidden_flag, count(*) AS rows
FROM ki_game_date
GROUP BY hidden_flag
ORDER BY hidden_flag NULLS FIRST;

\echo '=== 5. Игры, у которых есть скрытые даты (первые 20)'
SELECT game_id, "order", begin, "time"
FROM ki_game_date
WHERE hidden_flag IS DISTINCT FROM 0
ORDER BY game_id, "order"
LIMIT 20;

\echo '=== 6. Игры без даты order = 0, без дат вообще, с дублями и пропусками в order'
WITH per_game AS (
    SELECT g.id,
           count(d.game_date_id)                          AS dates,
           count(*) FILTER (WHERE d."order" = 0)          AS current_dates,
           count(DISTINCT d."order")                      AS distinct_orders,
           coalesce(max(d."order"), -1)                   AS max_order
    FROM ki_games g
    LEFT JOIN ki_game_date d ON d.game_id = g.id
    GROUP BY g.id
)
SELECT count(*) FILTER (WHERE dates = 0)                                  AS no_dates,
       count(*) FILTER (WHERE dates > 0 AND current_dates = 0)            AS no_current_date,
       count(*) FILTER (WHERE distinct_orders < dates)                    AS duplicate_orders,
       count(*) FILTER (WHERE dates > 0 AND max_order + 1 <> distinct_orders) AS gaps_in_order
FROM per_game;

\echo '=== 6. Даты, ссылающиеся на несуществующую игру'
SELECT count(*) AS orphan_dates
FROM ki_game_date d
LEFT JOIN ki_games g ON g.id = d.game_id
WHERE g.id IS NULL;

\echo '=== 6. Даты с time < 1 или NULL (домен требует длительность ≥ 1)'
SELECT count(*) AS bad_duration
FROM ki_game_date
WHERE "time" IS NULL OR "time" < 1;

\echo '=== 7. Субрегионы, чей регион отсутствует в ki_regions, и игры в них'
SELECT sr.region_id,
       count(DISTINCT sr.sub_region_id) AS sub_regions,
       count(g.id)                      AS games,
       count(g.id) FILTER (WHERE g.deleted_flag = 0) AS published_games
FROM ki_sub_regions sr
LEFT JOIN ki_regions r ON r.region_id = sr.region_id
LEFT JOIN ki_games g ON g.sub_region_id = sr.sub_region_id
WHERE r.region_id IS NULL
GROUP BY sr.region_id
ORDER BY sr.region_id;

\echo '=== 7. Игры с субрегионом, которого нет в ki_sub_regions'
SELECT count(*) AS games_with_unknown_sub_region
FROM ki_games g
LEFT JOIN ki_sub_regions sr ON sr.sub_region_id = g.sub_region_id
WHERE sr.sub_region_id IS NULL;

\echo '=== 8. Дубли названий субрегионов (в т. ч. «Франция» 156/172) и что на них ссылается'
SELECT sr.sub_region_name,
       sr.sub_region_id,
       sr.region_id,
       (SELECT count(*) FROM ki_games g WHERE g.sub_region_id = sr.sub_region_id)    AS games,
       (SELECT count(*) FROM ki_polygons p WHERE p.sub_region_id = sr.sub_region_id) AS polygons
FROM ki_sub_regions sr
WHERE lower(trim(sr.sub_region_name)) IN (
    SELECT lower(trim(sub_region_name))
    FROM ki_sub_regions
    GROUP BY lower(trim(sub_region_name))
    HAVING count(*) > 1)
ORDER BY lower(trim(sr.sub_region_name)), sr.sub_region_id;

\echo '=== 9. ki_games.email: пусто / NULL / без @ / с пробелами или несколькими адресами'
SELECT count(*) FILTER (WHERE email IS NULL)                                AS null_email,
       count(*) FILTER (WHERE email = '')                                   AS empty_email,
       count(*) FILTER (WHERE email <> '' AND position('@' IN email) = 0)   AS no_at,
       count(*) FILTER (WHERE email <> '' AND trim(email) <> email)         AS untrimmed,
       count(*) FILTER (WHERE email LIKE '%@%@%')                           AS several_at,
       count(*) FILTER (WHERE email LIKE '% %' OR email LIKE '%,%' OR email LIKE '%;%') AS separators
FROM ki_games;

\echo '=== 9. Примеры ki_games.email без @ (замаскировано, первые 20)'
SELECT id, left(email, 3) || '…' AS email_masked, length(email) AS len
FROM ki_games
WHERE email <> '' AND position('@' IN email) = 0
ORDER BY id
LIMIT 20;

\echo '=== 9. users.email: то же'
SELECT count(*) FILTER (WHERE email IS NULL)                                AS null_email,
       count(*) FILTER (WHERE email = '')                                   AS empty_email,
       count(*) FILTER (WHERE email <> '' AND position('@' IN email) = 0)   AS no_at,
       count(*) FILTER (WHERE email <> '' AND trim(email) <> email)         AS untrimmed,
       count(*) FILTER (WHERE email LIKE '%@%@%')                           AS several_at
FROM users;

\echo '=== 9. Дубли users.email без учёта регистра (учётки связываются по почте)'
SELECT count(*) AS duplicated_addresses, coalesce(sum(n), 0) AS accounts
FROM (SELECT lower(trim(email)) AS e, count(*) AS n
      FROM users
      WHERE email <> ''
      GROUP BY lower(trim(email))
      HAVING count(*) > 1) d;

\echo '=== 10. redirect_id по значению deleted_flag'
SELECT deleted_flag,
       count(*)                                    AS games,
       count(*) FILTER (WHERE redirect_id IS NOT NULL AND redirect_id <> 0) AS with_redirect
FROM ki_games
GROUP BY deleted_flag
ORDER BY deleted_flag;

\echo '=== 10. Редиректы: на себя, в никуда, цепочки'
SELECT count(*) FILTER (WHERE g.redirect_id = g.id)                       AS self_redirect,
       count(*) FILTER (WHERE t.id IS NULL)                               AS to_missing_game,
       count(*) FILTER (WHERE t.redirect_id IS NOT NULL AND t.redirect_id <> 0) AS chained
FROM ki_games g
LEFT JOIN ki_games t ON t.id = g.redirect_id
WHERE g.redirect_id IS NOT NULL AND g.redirect_id <> 0;

\echo '=== 10. redirect_id = 0 (а не NULL) — как трактовать'
SELECT count(*) AS zero_redirect FROM ki_games WHERE redirect_id = 0;

\echo '=== 11. Полигоны игр: 0, несуществующий, мета'
SELECT count(*) FILTER (WHERE g.polygon = 0)                         AS polygon_zero,
       count(*) FILTER (WHERE g.polygon <> 0 AND p.polygon_id IS NULL) AS polygon_missing,
       count(*) FILTER (WHERE p.meta_polygon <> 0)                    AS on_meta_polygon
FROM ki_games g
LEFT JOIN ki_polygons p ON p.polygon_id = g.polygon;

\echo '=== 11. Мета-полигоны и полигон с id 0'
SELECT p.polygon_id, p.polygon_name, p.sub_region_id, p.meta_polygon, p.deleted_flag,
       (SELECT count(*) FROM ki_games g WHERE g.polygon = p.polygon_id) AS games
FROM ki_polygons p
WHERE p.meta_polygon <> 0 OR p.polygon_id = 0
ORDER BY p.polygon_id;

\echo '=== 11. Значения meta_polygon'
SELECT meta_polygon, count(*) AS polygons FROM ki_polygons GROUP BY meta_polygon ORDER BY meta_polygon;

\echo '=== 12. ki_polygons.deleted_flag'
SELECT deleted_flag, count(*) AS polygons,
       sum((SELECT count(*) FROM ki_games g WHERE g.polygon = p.polygon_id)) AS games
FROM ki_polygons p
GROUP BY deleted_flag
ORDER BY deleted_flag;

\echo '=== 13. users.editor_flag'
SELECT editor_flag, count(*) AS users FROM users GROUP BY editor_flag ORDER BY editor_flag;

\echo '=== 40. Таблицы bastilia и old_games'
SELECT 'news' AS table_name, count(*) AS rows, max(news_date)::text AS latest FROM news
UNION ALL SELECT 'news_tags', count(*), NULL FROM news_tags
UNION ALL SELECT 'tags', count(*), NULL FROM tags
UNION ALL SELECT 'old_games', count(*), NULL FROM old_games;

\echo '=== 45. ki_zayavka_allrpg: открытые, привязанные к игре, привязанные к будущим играм'
SELECT count(*)                                         AS projects,
       count(*) FILTER (WHERE z.opened = 1)             AS opened,
       count(*) FILTER (WHERE z.game_id IS NOT NULL AND z.game_id <> 0) AS linked,
       count(*) FILTER (WHERE d.begin >= current_date)  AS linked_to_future_games,
       max(z.allrpg_zayvka_id)                          AS max_allrpg_id
FROM ki_zayavka_allrpg z
LEFT JOIN ki_game_date d ON d.game_id = z.game_id AND d."order" = 0;

\echo '=== 45. Последние события журнала, касающиеся allrpg (косвенный признак живой синхронизации)'
SELECT max(update_date) AS last_game_added_with_allrpg
FROM ki_updates u
JOIN ki_games g ON g.id = u.game_id
WHERE g.allrpg_info_id IS NOT NULL AND g.allrpg_info_id <> 0
  AND u.ki_update_type_id = 1;

ROLLBACK;
