namespace KogdaIgra.Domain.Games;

/// <summary>Кому видна игра (<c>show_flags</c>).</summary>
public enum GameVisibility
{
    /// <summary>«Нормальная».</summary>
    Public = 0,

    /// <summary>
    /// «Скрытая»: видна только редакторам календаря, в API отдаётся как <c>access-denied</c>,
    /// в письмах мастерам не упоминается среди пересечений.
    /// </summary>
    EditorsOnly = 1,
}
