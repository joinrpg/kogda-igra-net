using System.Text.Encodings.Web;
using System.Text.Json;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Portal;

/// <summary>Адреса поиска без страницы: форма (<c>search.php</c>) и подсказки (<c>api/search-suggest</c>).</summary>
internal static class SearchEndpoints
{
    public const string ShortAddress = "/find";

    private const string Parameter = "search";

    private static readonly string[] FormMethods = [HttpMethods.Get, HttpMethods.Head, HttpMethods.Post];

    private static readonly string[] ReadMethods = [HttpMethods.Get, HttpMethods.Head];

    private static readonly JsonSerializerOptions SuggestionJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static void MapSearch(this WebApplication app)
    {
        _ = app.MapMethods("/search.php", FormMethods, RedirectToSearch);
        _ = app.MapMethods("/api/search-suggest", ReadMethods, Suggest);
        _ = app.MapMethods("/api/search-suggest/index.php", ReadMethods, Suggest);
    }

    /// <summary>
    /// Запрос из <c>/find/{запрос}/</c>. Косую черту на конце адреса правило <c>.htaccess</c> отбрасывало; от
    /// косой черты самого запроса (<c>%2F</c>) она отличается только в <paramref name="path"/> — в параметре
    /// маршрута обе уже одинаковы.
    /// </summary>
    public static string ParseShortAddress(PathString path, string? routeText)
    {
        var text = routeText ?? "";
        return Normalize(path.Value!.EndsWith('/') && text.EndsWith('/') ? text[..^1] : text);
    }

    /// <summary>Нулевой символ Postgres в тексте не принимает, PHP его тоже выбрасывал.</summary>
    public static string Normalize(string? text) => (text ?? "").Replace("\0", "").Trim();

    /// <summary>Форма ничего не меняет, поэтому antiforgery-токен ей не нужен.</summary>
    private static async Task<IResult> RedirectToSearch(HttpRequest request, CancellationToken ct)
    {
        string? text = request.Query[Parameter];
        if (request.HasFormContentType && (await request.ReadFormAsync(ct)).TryGetValue(Parameter, out var formText))
        {
            text = formText;
        }

        return Results.Redirect($"{ShortAddress}/{Uri.EscapeDataString(Normalize(text))}");
    }

    /// <summary>Подсказки в формате OpenSearch: <c>["запрос", ["вариант", …]]</c>. Адрес — в <c>opensearch.xml</c>.</summary>
    private static async Task<IResult> Suggest(HttpRequest request, IGameRepository games, CancellationToken ct)
    {
        var text = Normalize(request.Query[Parameter]);
        var variants = await games.GetSearchSuggestions(text, ct);
        return Results.Text(
            $"[{ToJson(text)}, [{string.Join(", ", variants.Select(ToJson))}]]",
            "application/x-suggestions+json; charset=utf-8");
    }

    private static string ToJson(string text) => JsonSerializer.Serialize(text, SuggestionJson);
}
