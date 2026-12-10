namespace KogdaIgra.Domain.Games;

/// <summary>
/// Денормализованные счётчики и производные данные игры. Только для чтения: пересчитывает их
/// не форма, а сервисы (ADR 0003, раздел 9 — PHP-версия на них рассчитывает).
/// </summary>
/// <param name="ReviewCount"><c>review_count</c> — число видимых рецензий.</param>
/// <param name="PhotoCount"><c>photo_count</c> — число фото/видео.</param>
/// <param name="VkLikes"><c>vk_likes</c> — лайки виджета VK, для рейтинга «лучшие игры».</param>
/// <param name="LastUpdated">Время последней записи журнала по игре (<c>MAX(ki_updates.update_date)</c>).</param>
public sealed record GameStats(int ReviewCount, int PhotoCount, int VkLikes, DateTimeOffset? LastUpdated)
{
    public static GameStats Empty { get; } = new(0, 0, 0, null);
}
