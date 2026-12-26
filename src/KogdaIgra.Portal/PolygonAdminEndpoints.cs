using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Ids;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Users;
using KogdaIgra.Portal.Auth;

namespace KogdaIgra.Portal;

/// <summary>
/// Формы справочника полигонов — POST на <c>edit/polygons/index.php</c>. Сама страница — <c>PolygonAdmin.razor</c>,
/// на неё обработчик возвращает редиректом с итогом в <see cref="ResultParameter"/>.
/// </summary>
/// <remarks>Про отсутствие antiforgery-токена — <see cref="UserAdminEndpoints"/>.</remarks>
internal static class PolygonAdminEndpoints
{
    public const string Address = "/edit/polygons";

    public const string ResultParameter = "result";

    /// <summary>Только для поля ввода, как в PHP: старый полигон с длинным названием должен сохраняться.</summary>
    public const int MaxNameLength = 50;

    // Страница Blazor принимает и POST, поэтому обработчику формы нужен приоритет.
    public static void MapPolygonAdmin(this WebApplication app)
        => _ = app.MapPost(Address, Handle).WithOrder(-1).RequireAuthorization(nameof(Privilege.EditPolygons));

    private static async Task<IResult> Handle(
        HttpRequest request,
        CurrentUser currentUser,
        IGeographyRepository geography,
        CancellationToken ct)
    {
        var actor = new Actor.User((await currentUser.GetViewer()).UserId!);
        var form = request.HasFormContentType ? await request.ReadFormAsync(ct) : FormCollection.Empty;
        var id = int.TryParse(form["id"], out var value) && value > 0 ? new PolygonIdentification(value) : null;
        PolygonAdminResult? result = $"{form["action"]}" switch
        {
            "save" => await Save(id, form, geography, actor, ct),
            "delete" when id is not null => await geography.DeletePolygon(id, actor, ct) switch
            {
                PolygonDeletion.Deleted => PolygonAdminResult.Deleted,
                PolygonDeletion.HasGames => PolygonAdminResult.HasGames,
                _ => PolygonAdminResult.NotFound,
            },
            _ => null,
        };

        return Results.Redirect(result is null ? $"{Address}/" : $"{Address}/?{ResultParameter}={result}");
    }

    /// <summary>Без номера полигон добавляется, с номером — меняется.</summary>
    private static async Task<PolygonAdminResult> Save(
        PolygonIdentification? id,
        IFormCollection form,
        IGeographyRepository geography,
        Actor actor,
        CancellationToken ct)
    {
        // Нулевой символ Postgres в тексте не принимает.
        var name = $"{form["polygon_name"]}".Replace("\0", "").Trim();
        var region = int.TryParse(form["sub_region_id"], out var regionId)
            ? (await geography.GetRegions(ct)).FirstOrDefault(r => (int)r.Id == regionId)
            : null;
        if (name.Length == 0 || region is null)
        {
            return PolygonAdminResult.Invalid;
        }

        if (id is null)
        {
            _ = await geography.AddPolygon(name, region.Id, actor, ct);
            return PolygonAdminResult.Saved;
        }

        return await geography.UpdatePolygon(id, name, region.Id, actor, ct)
            ? PolygonAdminResult.Saved
            : PolygonAdminResult.NotFound;
    }
}

/// <summary>Чем закончилась отправка формы.</summary>
internal enum PolygonAdminResult
{
    Saved,
    Deleted,
    Invalid,
    HasGames,
    NotFound,
}
