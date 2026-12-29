using Npgsql;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Чтение состояния БД для ассертов write-тестов: по ADR 0001 такой тест проверяет
/// и HTTP-ответ, и то, что реально легло в таблицы.
/// </summary>
public static class Database
{
    public static async Task<T?> ScalarAsync<T>(
        string connectionString,
        string sql,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);
        var value = await command.ExecuteScalarAsync(cancellationToken);

        return value is null or DBNull ? default : (T)value;
    }

    /// <summary>Подготовка данных, которых нет в засеве. Базу потом сбросить.</summary>
    public static async Task ExecuteAsync(string connectionString, string sql)
        => _ = await ScalarAsync<object>(connectionString, sql);

    /// <summary>Запись, слитая с другой: удалена, без дат, с только что сделанной записью в журнале. Базу потом сбросить.</summary>
    public static async Task InsertMergedGameAsync(string connectionString, int id, int mainGameId)
        => _ = await ScalarAsync<object>(connectionString, $"""
            INSERT INTO ki_games (id, name, type, polygon, sub_region_id, status, deleted_flag, redirect_id)
            VALUES ({id}, 'Слитая', 1, 900, 3, 0, 1, {mainGameId});
            INSERT INTO ki_updates (ki_update_id, game_id, update_date, ki_update_type_id, user_id)
            VALUES (9990, {id}, NOW(), 1, 0);
            """);

    /// <summary>Количество строк, удовлетворяющих условию.</summary>
    public static async Task<long> CountAsync(
        string connectionString,
        string table,
        string where,
        CancellationToken cancellationToken = default)
        => await ScalarAsync<long>(connectionString, $"SELECT count(*) FROM {table} WHERE {where}", cancellationToken);
}
