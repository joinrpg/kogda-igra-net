namespace KogdaIgra.Domain.Suggestions;

/// <summary>
/// Ссылка на анонс, которую посетитель оставил вместо заполнения формы (<c>ki_add_uri</c>,
/// <c>/api/game/add.php</c>). Редактор по ней заводит игру или отклоняет.
/// </summary>
/// <param name="IsResolved"><c>resolved</c>: обработана (игра заведена или ссылка отклонена).</param>
public sealed record GameSuggestion(GameSuggestionIdentification Id, GameSuggestionSource Source, bool IsResolved);
