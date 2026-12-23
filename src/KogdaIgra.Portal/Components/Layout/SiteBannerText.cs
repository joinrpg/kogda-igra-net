namespace KogdaIgra.Portal.Components.Layout;

/// <summary>Объявление над меню (<c>TopMenu::show_site_banner</c>): уровень и текст, где адреса стали ссылками.</summary>
/// <param name="Level">Суффикс класса <c>site_banner_…</c>.</param>
internal sealed record SiteBannerText(string Level, IReadOnlyList<SiteBannerText.Part> Parts)
{
    private const string DefaultLevel = "warn";
    private static readonly string[] Levels = ["info", DefaultLevel, "danger"];
    private static readonly string[] Schemes = ["http://", "https://"];

    internal sealed record Part(string Text, bool IsLink);

    /// <returns><see langword="null"/>, если объявления нет.</returns>
    public static SiteBannerText? Parse(string? banner)
    {
        if (string.IsNullOrWhiteSpace(banner))
        {
            return null;
        }

        var text = banner.Trim();
        var level = Levels.FirstOrDefault(l => text.StartsWith($"{l}:", StringComparison.OrdinalIgnoreCase));
        return level is null
            ? new SiteBannerText(DefaultLevel, SplitLinks(text))
            : new SiteBannerText(level, SplitLinks(text[(level.Length + 1)..].TrimStart()));
    }

    private static List<Part> SplitLinks(string text)
    {
        var parts = new List<Part>();
        var textStart = 0;
        var position = 0;
        while (position < text.Length)
        {
            var scheme = Schemes.FirstOrDefault(s => string.CompareOrdinal(text, position, s, 0, s.Length) == 0);
            if (scheme is null)
            {
                position++;
                continue;
            }

            // Адрес — всё до пробела. Голая схема ссылкой не становится.
            var end = position + scheme.Length;
            while (end < text.Length && !char.IsWhiteSpace(text[end]))
            {
                end++;
            }

            if (end > position + scheme.Length)
            {
                if (position > textStart)
                {
                    parts.Add(new Part(text[textStart..position], IsLink: false));
                }

                parts.Add(new Part(text[position..end], IsLink: true));
                textStart = end;
            }

            position = end;
        }

        if (textStart < text.Length)
        {
            parts.Add(new Part(text[textStart..], IsLink: false));
        }

        return parts;
    }
}
