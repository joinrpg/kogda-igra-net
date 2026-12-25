using JoinRpg.Common.PrimitiveTypes;
using KogdaIgra.Domain.Ids;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Portal;

/// <summary>
/// Формы управления учётками: <c>edit/users/index.php</c> (POST) и <c>edit/users/by-email/</c>. Сама страница —
/// <c>UserAdmin.razor</c>, сюда она возвращается редиректом с итогом в <see cref="ResultParameter"/>.
/// </summary>
/// <remarks>
/// Antiforgery-токена у форм пока нет (ADR 0003, раздел 6). С чужого сайта их не отправить: cookie входа —
/// <c>SameSite=Lax</c>, и с чужим POST браузер её не посылает.
/// </remarks>
internal static class UserAdminEndpoints
{
    public const string Address = "/edit/users";

    public const string ResultParameter = "result";

    private static readonly string[] AllMethods = [HttpMethods.Get, HttpMethods.Head, HttpMethods.Post];

    public static void MapUserAdmin(this WebApplication app)
    {
        // Страница Blazor принимает и POST, поэтому обработчику формы нужен приоритет.
        var forms = app.MapGroup(Address).RequireAuthorization(nameof(Privilege.UsersControl)).WithOrder(-1);
        _ = forms.MapPost("/", (HttpRequest request, IUserRepository users, CancellationToken ct) => Save(null, request, users, ct));
        _ = forms.MapPost("/{id:int:min(1)}", (int id, HttpRequest request, IUserRepository users, CancellationToken ct) => Save(id, request, users, ct));
        _ = forms.MapMethods("/by-email", AllMethods, FindByEmail);
    }

    private static async Task<IResult> Save(int? routeId, HttpRequest request, IUserRepository users, CancellationToken ct)
    {
        var form = await ReadForm(request, ct);
        if (!int.TryParse(form["id"], out var id))
        {
            id = routeId ?? 0;
        }

        if (id <= 0 || await users.Get(new SiteUserIdentification(id), ct) is not { } user)
        {
            return Results.NotFound();
        }

        UserAdminResult? result = null;
        if (form.TryGetValue("new_email", out var newEmail))
        {
            result = !Email.TryParse($"{newEmail}".Trim(), null, out var email)
                ? UserAdminResult.EmailInvalid
                : await users.TryChangeEmail(user.Id, email, ct) ? UserAdminResult.EmailChanged : UserAdminResult.EmailTaken;
        }

        if (FindPrivilege(form["revoke"]) is { } revoked)
        {
            await users.Revoke(user.Id, revoked, ct);
            result = UserAdminResult.Revoked;
        }

        if (FindPrivilege(form["grant"]) is { } granted)
        {
            await users.Grant(user.Id, granted, ct);
            result = UserAdminResult.Granted;
        }

        var query = result is null ? "" : $"?{ResultParameter}={result}";
        return Results.Redirect($"{Address}/{user.Id.Value}{query}");
    }

    /// <summary>Незнакомой почте заводится учётка, как в PHP: так права выдают до первого входа.</summary>
    private static async Task<IResult> FindByEmail(HttpRequest request, IUserRepository users, CancellationToken ct)
    {
        var form = await ReadForm(request, ct);
        return Email.TryParse($"{form["username"]}".Trim(), null, out var email)
            ? Results.Redirect($"{Address}/{(await users.GetOrCreateByEmail(email, ct)).Id.Value}")
            : Results.Redirect("/");
    }

    private static async Task<IFormCollection> ReadForm(HttpRequest request, CancellationToken ct)
        => request.HasFormContentType ? await request.ReadFormAsync(ct) : FormCollection.Empty;

    private static Privilege? FindPrivilege(string? id)
        => int.TryParse(id, out var value) && Enum.IsDefined((Privilege)value) ? (Privilege)value : null;
}

/// <summary>Чем закончилась отправка формы.</summary>
internal enum UserAdminResult
{
    Granted,
    Revoked,
    EmailChanged,
    EmailTaken,
    EmailInvalid,
}
