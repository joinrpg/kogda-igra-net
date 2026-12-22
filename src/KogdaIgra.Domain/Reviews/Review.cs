using KogdaIgra.Domain.Authors;

namespace KogdaIgra.Domain.Reviews;

/// <summary>Рецензия на игру — ссылка на внешний текст (<c>ki_review</c>).</summary>
/// <param name="IsVisible">
/// <c>show_review_flag</c>. Рецензии не удаляются, а скрываются; счётчик <c>ki_games.review_count</c>
/// учитывает только видимые.
/// </param>
public sealed record Review(
    ReviewIdentification Id,
    KogdaIgraIdentification GameId,
    ContentAuthor Author,
    ReviewLocation Location,
    bool IsVisible);

/// <summary>Где лежит текст рецензии.</summary>
public closed record ReviewLocation
{
    /// <summary>
    /// Тема на форуме rpg.ru (<c>topic_id &gt; 0</c>) — наследие, только чтение: форум мёртв. PHP пишет
    /// <c>topic_id</c> из POST (в форме поля нет), порт его игнорирует — новые рецензии всегда <see cref="ExternalLink"/>.
    /// </summary>
    public sealed record ForumRpgRuTopic(int TopicId) : ReviewLocation;

    /// <summary>Произвольная ссылка (<c>review_uri</c>), когда темы нет.</summary>
    public sealed record ExternalLink(string Uri) : ReviewLocation;

    /// <summary>Правило выбора из <c>Review::get_review_uri</c>: тема форума побеждает ссылку.</summary>
    public static ReviewLocation FromLegacy(int? topicId, string? reviewUri)
        => topicId is > 0 and var topic ? new ForumRpgRuTopic(topic) : new ExternalLink(reviewUri ?? "");

    public string Href => this switch
    {
        ForumRpgRuTopic forum => $"http://forum.rpg.ru/index.php?showtopic={forum.TopicId}",
        ExternalLink link => link.Uri,
    };
}
