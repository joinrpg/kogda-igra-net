using KogdaIgra.Domain.Journal;

namespace KogdaIgra.Domain.Games;

/// <summary>
/// Игра, которой ещё нет в БД: результат формы «Добавить игру». Id выдаёт хранилище.
/// </summary>
/// <remarks>
/// Две фабрики — потому что у PHP два разных сценария в одной функции (<c>do_game_update</c> с <c>$user_add</c>):
/// редактор заводит игру сразу в календарь, посетитель (в том числе аноним) — на модерацию,
/// и тогда его редакторские поля игнорируются.
/// </remarks>
public sealed record NewGame(
    GameDescription Description,
    GameEditorialData Editorial,
    DateRange FirstDate,
    GameModeration Moderation,
    UpdateType CreationEvent,
    GameSuggestionIdentification? ResolvesSuggestion)
{
    /// <summary>Редактор добавляет игру: она сразу опубликована, в журнале «Добавлена новая игра».</summary>
    public static NewGame ByEditor(
        GameDescription description,
        GameEditorialData editorial,
        DateRange firstDate,
        GameSuggestionIdentification? fromSuggestion = null)
        => new(description, editorial, firstDate, GameModeration.Active, UpdateType.GameAdded, fromSuggestion);

    /// <summary>
    /// Посетитель предлагает игру: на модерацию, редакторские поля по умолчанию,
    /// в журнале «Игра добавлена пользователем», редакторам — письмо «требуется модерация».
    /// </summary>
    public static NewGame ByVisitor(GameDescription description, DateRange firstDate)
        => new(description, GameEditorialData.ForVisitorSubmission, firstDate, GameModeration.Pending, UpdateType.GameSuggested, null);

    /// <summary>Нужна ли игре проверка редактором.</summary>
    public bool RequiresModeration => Moderation is GameModeration.PendingModeration;

    /// <summary>Готовая игра после выдачи id хранилищем.</summary>
    public Game WithId(KogdaIgraIdentification id)
        => new(id, Description, Editorial, GameSchedule.Single(FirstDate), Moderation, GameStats.Empty);
}
