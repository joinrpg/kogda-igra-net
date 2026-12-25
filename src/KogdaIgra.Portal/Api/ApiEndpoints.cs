using System.Globalization;
using JoinRpg.Common.PrimitiveTypes;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Ids;
using KogdaIgra.Domain.Repositories;

namespace KogdaIgra.Portal.Api;

/// <summary>
/// JSON API на чтение: <c>/api/game/</c>, <c>/api/changed/</c>, <c>/api/allrpg-info/</c>. Им пользуются
/// joinrpg.ru и rating.bastilia.ru, поэтому имена, порядок и типы полей — как в PHP.
/// </summary>
/// <remarks>Запись (<c>add.php</c>, <c>update-likes.php</c>, <c>update-allrpg.php</c>) — в #110.</remarks>
internal static class ApiEndpoints
{
    private static readonly string[] Methods = [HttpMethods.Get, HttpMethods.Head];

    private static readonly object EmptyObject = new();

    public static void MapApi(this WebApplication app)
    {
        _ = app.MapMethods("/api/game/{id:long:min(0)}", Methods, (long id, IGameRepository games, CancellationToken ct) => GetGame(id, games, ct));
        _ = app.MapMethods(
            "/api/game/get-by-id.php",
            Methods,
            (string? id, IGameRepository games, CancellationToken ct) => GetGame(ParseNumber(id), games, ct));

        _ = app.MapMethods(
            "/api/changed/{timestamp:long:min(0)}",
            Methods,
            (long timestamp, IGameRepository games, CancellationToken ct) => GetChanged(timestamp, games, ct));
        _ = app.MapMethods(
            "/api/game/changed.php",
            Methods,
            (string? timestamp, IGameRepository games, CancellationToken ct) => GetChanged(ParseNumber(timestamp), games, ct));

        _ = app.MapMethods(
            "/api/allrpg-info/{id:long:min(0)}",
            Methods,
            (long id, IGameRepository games, CancellationToken ct) => FindByAllrpgEvent(id, games, ct));
        _ = app.MapMethods(
            "/api/allrpg-info/find-by-id.php",
            Methods,
            (string? id, IGameRepository games, CancellationToken ct) => FindByAllrpgEvent(ParseNumber(id), games, ct));
    }

    private static async Task<IResult> GetGame(long id, IGameRepository games, CancellationToken ct)
    {
        if (id is <= 0 or > int.MaxValue)
        {
            return Results.Json(EmptyObject);
        }

        return await games.GetCard(new KogdaIgraIdentification((int)id), includeHistory: false, ct) switch
        {
            GameLookup<GameCard>.Redirect(var target) => Results.Json(new MergedGameJson((int)id, $"{target.Value}")),
            GameLookup<GameCard>.Found({ Game: var game }) when game.Moderation is GameModeration.PendingModeration
                => Results.Json(EmptyObject),
            GameLookup<GameCard>.Found({ Game: var game }) when game.Editorial.Visibility != GameVisibility.Public
                => Results.Json(new HiddenGameJson((int)id)),
            // Без записей в журнале PHP игру не находит, а joinrpg.ru без update_date подставил бы текущее время
            // и пропустил бы чужие правки при следующей синхронизации.
            GameLookup<GameCard>.Found({ Game.Stats.LastUpdated: null }) => Results.Json(EmptyObject),
            GameLookup<GameCard>.Found(var card) => Results.Json(GameJson.From(card)),
            GameLookup<GameCard>.NotFound => Results.Json(EmptyObject),
        };
    }

    private static async Task<IResult> GetChanged(long timestamp, IGameRepository games, CancellationToken ct)
    {
        var since = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(
            timestamp,
            0,
            DateTimeOffset.MaxValue.ToUnixTimeSeconds()));
        var changed = await games.GetChangedSince(since, ct);
        return Results.Json(changed
            .Where(c => c.State is not GameLookup<GameModeration>.Found(GameModeration.PendingModeration))
            .Select(ToJson));

        static object ToJson((KogdaIgraIdentification Id, GameLookup<GameModeration> State, DateTimeOffset UpdatedAt) changed)
            => changed.State switch
            {
                GameLookup<GameModeration>.Redirect(var target) => new MergedGameJson(changed.Id.Value, $"{target.Value}"),
                GameLookup<GameModeration>.Found(var moderation) => new ChangedGameJson(
                    changed.Id.Value,
                    $"{GameJson.ToDeletedFlag(moderation)}",
                    GameJson.FormatTime(changed.UpdatedAt)),
                GameLookup<GameModeration>.NotFound => throw new InvalidOperationException($"Нет игры {changed.Id}"),
            };
    }

    private static async Task<IResult> FindByAllrpgEvent(long id, IGameRepository games, CancellationToken ct)
        => id is > 0 and <= int.MaxValue && await games.FindByAllrpgEvent(new AllrpgEventIdentification((int)id), ct) is { } game
            ? Results.Json(new AllrpgLinkJson(game.Id.Value, (int)id, $"/game/{game.Id.Value}"))
            : Results.Json(EmptyObject);

    /// <summary><c>intval</c>: цифры в начале строки, а если их нет — 0.</summary>
    private static long ParseNumber(string? text)
    {
        var digits = string.Concat((text ?? "").Trim().TakeWhile(char.IsAsciiDigit));
        return digits.Length == 0 ? 0
            : long.TryParse(digits, CultureInfo.InvariantCulture, out var number) ? number
            : long.MaxValue;
    }
}
