using System.Linq.Expressions;
using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Dal.Repositories;

/// <summary>Учётки и их права (<c>user_funcs.php</c>).</summary>
internal sealed class UserRepository(IDbContextFactory<KogdaIgraDbContext> contextFactory, CalendarClock clock) : IUserRepository
{
    public async Task<SiteUser?> Get(SiteUserIdentification id, CancellationToken ct)
        => (await Load(u => u.UserId == id, ct)).SingleOrDefault();

    public async Task<SiteUser?> FindByName(string username, CancellationToken ct)
        => (await Load(u => u.Username == username, ct)).FirstOrDefault();

    /// <remarks>
    /// Регистр не важен, как в <c>get_user_by_email</c>, но адрес сравнивается целиком: в PHP он — шаблон
    /// <c>ILIKE</c>, и <c>_</c> в нём подходит к любому символу, то есть к чужой почте.
    /// </remarks>
    /// <exception cref="InvalidDataException">Почта записана у нескольких учёток: выбирать наугад нельзя.</exception>
    public async Task<SiteUser?> FindByEmail(Email email, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await FindByEmail(context, email, ct);
    }

    public Task<IReadOnlyList<SiteUser>> GetAll(CancellationToken ct) => Load(u => true, ct);

    /// <remarks>
    /// Уникальности почты в схеме нет, поэтому поиск и создание идут под блокировкой: иначе два одновременных
    /// первых входа завели бы две учётки, и дальше вход по этой почте был бы ошибкой.
    /// </remarks>
    /// <exception cref="InvalidDataException">Почта записана у нескольких учёток.</exception>
    public async Task<SiteUser> SignIn(Email email, CancellationToken ct)
    {
        await using var strategyContext = await contextFactory.CreateDbContextAsync(ct);
        return await strategyContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var context = await contextFactory.CreateDbContextAsync(ct);
            await using var transaction = await context.Database.BeginTransactionAsync(ct);
            _ = await context.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtext(lower({email.Value})))", ct);

            var visitedOn = clock.Now.ToUniversalTime();
            if (await FindByEmail(context, email, ct) is { } known)
            {
                _ = await context.Users.Where(u => u.UserId == known.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(u => u.LastVisit, visitedOn), ct);
            }
            else
            {
                _ = context.Users.Add(new User
                {
                    Username = email.Value,
                    Email = email.Value,
                    LastVisit = visitedOn,
                    CreateDate = clock.Today,
                    EditorFlag = 0,
                });
                _ = await context.SaveChangesAsync(ct);
            }

            var user = await FindByEmail(context, email, ct);
            await transaction.CommitAsync(ct);
            return user!;
        });
    }

    // Права и привязка автора — #90 и #107.
    public Task Grant(SiteUserIdentification id, Privilege privilege, CancellationToken ct) => throw new NotImplementedException();

    public Task Revoke(SiteUserIdentification id, Privilege privilege, CancellationToken ct) => throw new NotImplementedException();

    public Task LinkAuthor(AuthorName author, SiteUserIdentification userId, CancellationToken ct) => throw new NotImplementedException();

    private async Task<IReadOnlyList<SiteUser>> Load(Expression<Func<User, bool>> filter, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await Load(context, filter, ct);
    }

    private static async Task<SiteUser?> FindByEmail(KogdaIgraDbContext context, Email email, CancellationToken ct)
    {
        const string escape = @"\";
        var pattern = email.Value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        var users = await Load(context, u => EF.Functions.ILike(u.Email!.Trim(), pattern, escape), ct);
        return users.Count <= 1
            ? users.SingleOrDefault()
            : throw new InvalidDataException(
                $"Одна почта у нескольких учёток: {string.Join(", ", users.Select(u => u.Id.Value))}");
    }

    private static async Task<IReadOnlyList<SiteUser>> Load(
        KogdaIgraDbContext context,
        Expression<Func<User, bool>> filter,
        CancellationToken ct)
    {
        var users = await context.Users.AsNoTracking()
            .Include(u => u.Privileges)
            .Where(filter)
            .OrderBy(u => u.Username).ThenBy(u => u.UserId)
            .ToListAsync(ct);
        return [.. users.Select(ToSiteUser)];
    }

    /// <remarks>Право, которого нет в <see cref="Privilege"/>, пропускается: кодом PHP оно тоже не проверяется.</remarks>
    /// <exception cref="InvalidDataException">У учётки нет имени.</exception>
    internal static SiteUser ToSiteUser(User user)
        => new(
            user.UserId,
            string.IsNullOrWhiteSpace(user.Username)
                ? throw new InvalidDataException($"Учётка {user.UserId.Value} без имени")
                : user.Username,
            LegacyMapping.ToEmail(user.Email),
            user.LastVisit,
            user.CreateDate,
            [.. user.Privileges.Select(p => (Privilege)p.Pid).Where(Enum.IsDefined)]);
}
