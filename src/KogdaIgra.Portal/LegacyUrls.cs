using System.Collections.Frozen;

namespace KogdaIgra.Portal;

/// <summary>Редиректы со старых доменов и адресов — правила <c>public_html/.htaccess</c>.</summary>
internal static class LegacyUrls
{
    private const string MainSite = "https://kogda-igra.ru";

    /// <summary>HEAD — для проверяльщиков ссылок: <c>MapGet</c> его не принимает.</summary>
    private static readonly string[] Methods = [HttpMethods.Get, HttpMethods.Head];

    private static readonly FrozenDictionary<string, string> OldDomains = new Dictionary<string, string>
    {
        ["www.kogda-igra.ru"] = MainSite,
        ["kogda-igra.spb.ru"] = $"{MainSite}/spb",
        ["www.kogda-igra.spb.ru"] = $"{MainSite}/spb",
        ["kogda-igra.msk.ru"] = $"{MainSite}/msk",
        ["www.kogda-igra.msk.ru"] = $"{MainSite}/msk",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Уводит со старых доменов на основной с тем же путём. Ставится до остальных обработчиков.</summary>
    public static void UseLegacyDomainRedirects(this WebApplication app)
        => app.Use((context, next) =>
        {
            var request = context.Request;
            if (!OldDomains.TryGetValue(request.Host.Host, out var target))
            {
                return next(context);
            }

            context.Response.Redirect($"{target}{request.Path.ToUriComponent()}{request.QueryString}", permanent: true);
            return Task.CompletedTask;
        });

    public static void MapLegacyUrls(this WebApplication app)
    {
        // Страницы рецензий давно переехали на страницу игры.
        _ = app.MapMethods(
            "/reviews/{id:int}",
            Methods,
            (int id, HttpRequest request) => Results.Redirect($"/game/{id}/{request.QueryString}", permanent: true));

        // Исходники PHP-версии, которые когда-то лежали внутри сайта.
        _ = app.MapMethods("/appcode/{**path}", Methods, () => Results.Redirect("/"));
    }
}
