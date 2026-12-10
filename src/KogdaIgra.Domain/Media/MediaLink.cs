namespace KogdaIgra.Domain.Media;

/// <summary>
/// Что лежит по ссылке фотоотчёта. В БД — одна строка <c>photo_uri</c>, тип угадывается
/// по подстроке (<c>Media::create</c> в <c>media.php</c>): сначала Vimeo, потом YouTube, иначе фото.
/// </summary>
public closed record MediaLink
{
    /// <summary>Исходная строка из БД, как её ввёл пользователь.</summary>
    public required string RawUri { get; init; }

    /// <summary>Видео на Vimeo; <see cref="VideoId"/> — всё, что после <c>vimeo.com/</c>.</summary>
    public sealed record VimeoVideo(string VideoId) : MediaLink;

    /// <summary>Видео на YouTube с распознанным id.</summary>
    public sealed record YouTubeVideo(string VideoId) : MediaLink;

    /// <summary>
    /// Фото или фотоальбом. Превью рисует сам сайт (<c>/photo/preview/{id}</c>).
    /// <see cref="RawUri"/> может быть пустым: тогда фото без внешней ссылки.
    /// </summary>
    public sealed record Photo : MediaLink;

    /// <summary>
    /// Разбор ссылки. YouTube понимается во всех формах, которые выдаёт сам YouTube:
    /// <c>watch?v=</c>, <c>youtu.be/</c>, <c>embed/</c>, <c>shorts/</c>; ссылка на YouTube без id видео —
    /// просто ссылка.
    /// </summary>
    /// <remarks>
    /// Расхождение с PHP: там YouTube опознаётся по <c>youtube.com/</c>, а id — весь хвост после
    /// <c>watch?v=</c>, так что <c>youtu.be</c> становится фото, а прочие формы дают мусорный id
    /// (<see href="https://github.com/joinrpg/kogda-igra/issues/160">joinrpg/kogda-igra#160</see>).
    /// </remarks>
    public static MediaLink Parse(string? rawUri)
    {
        var uri = rawUri ?? "";
        if (TryTail(uri, "vimeo.com/", out var vimeoId))
        {
            return new VimeoVideo(vimeoId) { RawUri = uri };
        }

        return FindYouTubeId(uri) is { } youTubeId
            ? new YouTubeVideo(youTubeId) { RawUri = uri }
            : new Photo { RawUri = uri };
    }

    private static readonly string[] YouTubePathMarkers = ["youtu.be/", "youtube.com/embed/", "youtube.com/shorts/"];

    private static string? FindYouTubeId(string uri)
    {
        foreach (var marker in YouTubePathMarkers)
        {
            if (TryTail(uri, marker, out var tail))
            {
                return CutVideoId(tail);
            }
        }

        if (!TryTail(uri, "youtube.com/watch?", out var query))
        {
            return null;
        }

        foreach (var parameter in query.Split('&'))
        {
            if (parameter.StartsWith("v=", StringComparison.Ordinal))
            {
                return CutVideoId(parameter[2..]);
            }
        }

        return null;
    }

    private static string? CutVideoId(string tail)
    {
        var end = tail.IndexOfAny(['?', '&', '#', '/']);
        var id = end < 0 ? tail : tail[..end];
        return id.Length > 0 ? id : null;
    }

    private static bool TryTail(string uri, string marker, out string tail)
    {
        var position = uri.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        tail = position < 0 ? "" : uri[(position + marker.Length)..];
        return position >= 0;
    }

    public bool IsVideo => this is VimeoVideo or YouTubeVideo;
}
