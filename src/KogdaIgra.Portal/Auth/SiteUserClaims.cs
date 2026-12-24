using System.Security.Claims;
using KogdaIgra.Domain.Ids;

namespace KogdaIgra.Portal.Auth;

/// <summary>Номер учётки в cookie — замена <c>$_SESSION['user_id']</c>.</summary>
/// <remarks>Отдельный claim, а не <see cref="ClaimTypes.NameIdentifier"/>: в нём общий пакет хранит номер на joinrpg.ru.</remarks>
public static class SiteUserClaims
{
    private const string UserIdClaimType = "kogda-igra-user-id";

    public static Claim Create(SiteUserIdentification id) => new(UserIdClaimType, $"{id.Value}");

    public static SiteUserIdentification? FindSiteUserId(this ClaimsPrincipal principal)
        => int.TryParse(principal.FindFirstValue(UserIdClaimType), out var id) ? new SiteUserIdentification(id) : null;
}
