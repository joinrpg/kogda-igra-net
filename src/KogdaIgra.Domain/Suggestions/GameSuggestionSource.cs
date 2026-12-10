using System.Globalization;

namespace KogdaIgra.Domain.Suggestions;

/// <summary>
/// Откуда пришло предложение игры (<c>ki_add_uri</c>): строка ввода разбирается в
/// <c>add_uri</c> (<c>logic/edit.php</c>).
/// </summary>
public closed record GameSuggestionSource
{
    /// <summary>Произвольная ссылка на анонс (<c>uri</c>).</summary>
    public sealed record Link(string Uri) : GameSuggestionSource;

    /// <summary>Ссылка на карточку allrpg.info, из которой удалось вынуть id события (<c>allrpg_info_id</c>).</summary>
    public sealed record AllrpgEvent(AllrpgEventIdentification EventId) : GameSuggestionSource;

    /// <summary>
    /// Разбор ввода: ссылка <c>inf.allrpg.info/events/&lt;число&gt;/</c> с любой схемой (или без неё)
    /// либо голое число — событие allrpg; всё остальное — просто ссылка.
    /// </summary>
    /// <remarks>
    /// Расхождение с PHP: там ввод разбирается заменами (<c>http:</c>, <c>/</c>, <c>inf.allrpg.infoevents</c>)
    /// и <c>intval</c>, поэтому ссылка с <c>https://</c> остаётся просто ссылкой
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/159">joinrpg/kogda-igra#159</see>).
    /// </remarks>
    public static GameSuggestionSource Parse(string input)
        => FindAllrpgEventId(input.Trim()) is { } id
            ? new AllrpgEvent(new AllrpgEventIdentification(id))
            : new Link(input);

    private static int? FindAllrpgEventId(string input)
    {
        if (TryParsePositive(input, out var plain))
        {
            return plain;
        }

        var withScheme = input.Contains("://", StringComparison.Ordinal) ? input : "http://" + input;
        if (!Uri.TryCreate(withScheme, UriKind.Absolute, out var uri)
            || !uri.Host.Equals("inf.allrpg.info", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries) is ["events", var raw]
            && TryParsePositive(raw, out var id)
                ? id
                : null;
    }

    private static bool TryParsePositive(string value, out int result)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) && result > 0;
}
