using KogdaIgra.Domain.Journal;

namespace KogdaIgra.Domain.Games;

/// <summary>
/// Жизненный цикл записи об игре: <c>deleted_flag</c> (<c>-1</c> / <c>0</c> / <c>1</c>).
/// </summary>
/// <remarks>
/// Слитой игры (<c>redirect_id</c>) здесь нет: такая запись — уже не игра, а редирект, см.
/// <see cref="GameLookup{T}.Redirect"/>.
/// </remarks>
public closed record GameModeration
{
    /// <summary><c>deleted_flag = -1</c>: игру добавил посетитель без прав, ждёт редактора.</summary>
    public sealed record PendingModeration : GameModeration;

    /// <summary><c>deleted_flag = 0</c>: игра в календаре.</summary>
    public sealed record Published : GameModeration;

    /// <summary><c>deleted_flag = 1</c>, без <c>redirect_id</c>: удалена редактором (или отклонена).</summary>
    public sealed record Deleted : GameModeration;

    public static GameModeration Pending { get; } = new PendingModeration();

    public static GameModeration Active { get; } = new Published();

    public static GameModeration Removed { get; } = new Deleted();

    /// <summary>Игра видна в календаре, участвует в очередях проблем и в индексе годов.</summary>
    public bool IsPublished => this is Published;

    /// <summary>
    /// Что записать в журнал, когда редактор сохраняет форму игры в этом состоянии (<c>do_game_update</c>):
    /// сохранение удалённой игры её восстанавливает, сохранение игры с модерации — одобряет.
    /// </summary>
    public UpdateType? EventOnEditorSave => this switch
    {
        PendingModeration => UpdateType.GameApproved,
        Deleted => UpdateType.GameRestored,
        Published => null,
    };
}
