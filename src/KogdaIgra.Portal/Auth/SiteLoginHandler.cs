using System.Security.Claims;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure.Auth;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Portal.Auth;

/// <summary>
/// Учётка сопоставляется по почте с id.joinrpg.ru, как в <c>login/joinrpg/index.php</c>: незнакомой почте
/// заводится новая.
/// </summary>
internal sealed class SiteLoginHandler(IUserRepository users) : IJoinUserLoginHandler
{
    public async Task HandleLoginAsync(
        UserIdentification userId,
        ClaimsPrincipal externalPrincipal,
        List<Claim> claims,
        CancellationToken cancellationToken)
    {
        var email = FindVerifiedEmail(externalPrincipal)
            ?? throw new LoginRejectedException("сервер входа не сообщил подтверждённую почту");

        try
        {
            claims.Add(SiteUserClaims.Create((await users.SignIn(email, cancellationToken)).Id));
        }
        catch (InvalidDataException e)
        {
            throw new LoginRejectedException(e.Message, e);
        }
    }

    /// <remarks>
    /// Почта решает, в чью учётку пустить, поэтому неподтверждённая не годится: любой указал бы на joinrpg.ru адрес
    /// редактора. Claims могут прийти дважды, из id_token и из user_info, — тогда они обязаны совпасть.
    /// </remarks>
    private static Email? FindVerifiedEmail(ClaimsPrincipal principal)
    {
        var emails = principal.FindAll("email").Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var verified = principal.FindAll("email_verified").Select(c => c.Value).ToList();

        return emails.Count == 1
            && verified.Count > 0
            && verified.All(v => string.Equals(v, "true", StringComparison.OrdinalIgnoreCase))
            && Email.TryParse(emails[0], provider: null, out var email)
                ? email
                : null;
    }
}

/// <summary>Сервер входа узнал пользователя, но на сайт его пускать нельзя.</summary>
internal sealed class LoginRejectedException(string message, Exception? innerException = null)
    : Exception(message, innerException);
