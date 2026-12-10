namespace KogdaIgra.Domain.Games;

/// <summary>
/// Поля, которые меняет только редактор календаря. При добавлении игры посетителем PHP их
/// игнорирует и ставит значения по умолчанию (<c>do_save</c> при <c>$user_add</c>) — это <see cref="ForVisitorSubmission"/>.
/// </summary>
/// <param name="HideEmail"><c>hide_email</c>: почта есть, но посетителям не показывается.</param>
/// <param name="EditorComment">
/// Внутренняя заметка редактора (<c>comment</c>). Непустая — игра в очереди «с комментарием».
/// </param>
/// <param name="AllrpgEventId">Связь с событием allrpg.info (<c>allrpg_info_id</c>).</param>
public sealed record GameEditorialData(
    GameStatus Status,
    GameVisibility Visibility,
    bool HideEmail,
    string? EditorComment,
    AllrpgEventIdentification? AllrpgEventId)
{
    public static GameEditorialData ForVisitorSubmission { get; } = new(GameStatus.Ok, GameVisibility.Public, false, null, null);

    public bool HasEditorComment => !string.IsNullOrEmpty(EditorComment);
}
