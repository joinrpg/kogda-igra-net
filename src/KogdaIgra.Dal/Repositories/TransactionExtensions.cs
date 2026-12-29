namespace KogdaIgra.Dal.Repositories;

internal static class TransactionExtensions
{
    /// <summary>
    /// Выполняет запись в одной транзакции. Стратегия повторов Npgsql требует, чтобы повторить можно было её всю,
    /// поэтому контекст на каждую попытку свой.
    /// </summary>
    public static async Task<T> InTransaction<T>(
        this IDbContextFactory<KogdaIgraDbContext> contextFactory,
        Func<KogdaIgraDbContext, Task<T>> action,
        CancellationToken ct)
    {
        await using var strategyContext = await contextFactory.CreateDbContextAsync(ct);
        return await strategyContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var context = await contextFactory.CreateDbContextAsync(ct);
            await using var transaction = await context.Database.BeginTransactionAsync(ct);
            var result = await action(context);
            await transaction.CommitAsync(ct);
            return result;
        });
    }

    /// <summary>
    /// Блокирует строку игры до конца транзакции. Нужна перед пересчётом счётчиков: иначе две одновременные
    /// записи не увидят друг друга и сохранят одинаковое число.
    /// </summary>
    public static Task LockGame(this KogdaIgraDbContext context, KogdaIgraIdentification gameId, CancellationToken ct)
        => context.Database.ExecuteSqlAsync($"SELECT 1 FROM ki_games WHERE id = {(long)gameId.Value} FOR UPDATE", ct);
}
