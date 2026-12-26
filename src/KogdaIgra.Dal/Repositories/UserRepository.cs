using System.Linq.Expressions;
using KogdaIgra.Dal.Entities;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Journal;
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

    /// <summary>За сколько месяцев считается активность в профиле.</summary>
    private const int ActivityMonths = 3;

    public async Task<UserProfile?> FindProfile(string username, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        if ((await Load(context, u => u.Username == username, ct)).FirstOrDefault() is not { } user)
        {
            return null;
        }

        var since = clock.Now.AddMonths(-ActivityMonths).ToUniversalTime();
        var recent = context.Updates.Where(u => u.UserId == user.Id && u.UpdateDate > since);
        var updateCount = await recent.CountAsync(ct);
        var newGamesCount = await recent.CountAsync(u => u.KiUpdateTypeId == (long)UpdateType.GameAdded, ct);

        var reviews = await context.LoadReviews(r => r.AuthorId == user.Id && r.ShowReviewFlag > 0, ct);
        var photos = await context.LoadPhotos(p => p.AuthorId == user.Id, ct);

        var gameIds = reviews.Select(r => r.Review.GameId).Concat(photos.Select(p => p.Photo.GameId)).Distinct().ToList();
        var gameNames = await context.Games.Where(g => gameIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name ?? "", ct);

        return new UserProfile(user, updateCount, newGamesCount, reviews, photos, gameNames);
    }

    /// <exception cref="InvalidDataException">Почта записана у нескольких учёток.</exception>
    public Task<SiteUser> SignIn(Email email, CancellationToken ct)
        => WithEmailLock(email, async context =>
        {
            var visitedOn = clock.Now.ToUniversalTime();
            var user = await FindOrCreate(context, email, visitedOn, ct);
            _ = await context.Users.Where(u => u.UserId == user.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.LastVisit, visitedOn), ct);
            return user with { LastVisit = visitedOn };
        }, ct);

    /// <remarks>
    /// Из учёток с общей почтой — самая старая, а не ошибка, как при входе: именно здесь администратор такую
    /// почту и меняет.
    /// </remarks>
    public Task<SiteUser> GetOrCreateByEmail(Email email, CancellationToken ct)
        => WithEmailLock(email, async context =>
            (await LoadByEmail(context, email, ct)).MinBy(u => u.Id.Value)
                ?? await FindOrCreate(context, email, lastVisit: null, ct), ct);

    public Task<bool> TryChangeEmail(SiteUserIdentification id, Email email, CancellationToken ct)
        => WithEmailLock(email, async context =>
        {
            if ((await LoadByEmail(context, email, ct)).Any(u => u.Id != id))
            {
                return false;
            }

            _ = await context.Users.Where(u => u.UserId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.Email, email.Value), ct);
            return true;
        }, ct);

    /// <remarks>Повторная выдача ничего не меняет; в PHP она упирается в первичный ключ и показывает ошибку базы.</remarks>
    public async Task Grant(SiteUserIdentification id, Privilege privilege, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        _ = await context.Database.ExecuteSqlAsync(
            $"INSERT INTO user_privs (uid, pid) VALUES ({id.Value}, {(int)privilege}) ON CONFLICT DO NOTHING", ct);
    }

    public async Task Revoke(SiteUserIdentification id, Privilege privilege, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        _ = await context.UserPrivs.Where(p => p.Uid == id && p.Pid == (long)privilege).ExecuteDeleteAsync(ct);
    }

    public Task LinkAuthor(AuthorName author, SiteUserIdentification userId, Actor actor, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            _ = await context.Reviews.Where(r => r.AuthorName == author.Value && r.AuthorId == null)
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.AuthorId, userId).SetProperty(r => r.AuthorName, (string?)null), ct);
            _ = await context.Photos.Where(p => p.PhotoAuthor == author.Value && p.AuthorId == null)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.AuthorId, userId).SetProperty(p => p.PhotoAuthor, (string?)null), ct);
            var record = new UpdateLogRecord(UpdateType.AuthorLinkedToUser, new UpdateSubject.User(userId), author.Value);
            await context.WriteUpdates([record], actor, clock.Now, ct);
            return true;
        }, ct);

    private async Task<IReadOnlyList<SiteUser>> Load(Expression<Func<User, bool>> filter, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        return await Load(context, filter, ct);
    }

    /// <summary>
    /// Уникальности почты в схеме нет, поэтому проверка и запись идут под блокировкой: иначе, например, два
    /// одновременных первых входа завели бы две учётки, и дальше вход по этой почте был бы ошибкой.
    /// </summary>
    private Task<T> WithEmailLock<T>(Email email, Func<KogdaIgraDbContext, Task<T>> action, CancellationToken ct)
        => contextFactory.InTransaction(async context =>
        {
            _ = await context.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtext(lower({email.Value})))", ct);
            return await action(context);
        }, ct);

    /// <summary><c>try_login_user_by_email</c>: у новой учётки имя — сама почта.</summary>
    private async Task<SiteUser> FindOrCreate(KogdaIgraDbContext context, Email email, DateTimeOffset? lastVisit, CancellationToken ct)
    {
        if (await FindByEmail(context, email, ct) is { } known)
        {
            return known;
        }

        _ = context.Users.Add(new User
        {
            Username = email.Value,
            Email = email.Value,
            LastVisit = lastVisit,
            CreateDate = clock.Today,
            EditorFlag = 0,
        });
        _ = await context.SaveChangesAsync(ct);
        return (await FindByEmail(context, email, ct))!;
    }

    private static Task<IReadOnlyList<SiteUser>> LoadByEmail(KogdaIgraDbContext context, Email email, CancellationToken ct)
    {
        const string escape = @"\";
        var pattern = email.Value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        return Load(context, u => EF.Functions.ILike(u.Email!.Trim(), pattern, escape), ct);
    }

    private static async Task<SiteUser?> FindByEmail(KogdaIgraDbContext context, Email email, CancellationToken ct)
    {
        var users = await LoadByEmail(context, email, ct);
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
