using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Portal.Auth;

/// <summary>
/// Кто открыл страницу (<c>get_user</c>, <c>check_my_priv</c>). В cookie лежит только номер учётки, а она сама
/// и её права читаются из базы один раз на запрос: права отзывают на <c>/edit/users/</c>, и ждать перелогина нельзя.
/// </summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor, IUserRepository users)
{
    private Task<SiteUser?>? loading;

    /// <returns><see langword="null"/> — гость или учётка, которой уже нет.</returns>
    public Task<SiteUser?> Get() => loading ??= Load();

    public async Task<Viewer> GetViewer()
        => await Get() is { } user ? new Viewer.SignedIn(user.Id, user.Privileges) : Viewer.Guest;

    private async Task<SiteUser?> Load()
    {
        var context = httpContextAccessor.HttpContext;
        return context?.User.FindSiteUserId() is { } id ? await users.Get(id, context.RequestAborted) : null;
    }
}
