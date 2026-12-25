using KogdaIgra.Domain.Calendar;

namespace KogdaIgra.Domain.Users;

/// <summary>Страница пользователя (<c>user/index.php</c>): учётка, её активность, рецензии и фото.</summary>
/// <param name="UpdateCount">Записей в журнале за три месяца (<c>get_editor_stat_by_id</c>).</param>
/// <param name="NewGamesCount">Из них — добавленных игр.</param>
/// <param name="Reviews">Кроме скрытых.</param>
/// <param name="GameNames">Названия игр, к которым относятся рецензии и фото; удалённой из базы игры здесь нет.</param>
public sealed record UserProfile(
    SiteUser User,
    int UpdateCount,
    int NewGamesCount,
    IReadOnlyList<ReviewView> Reviews,
    IReadOnlyList<PhotoView> Media,
    IReadOnlyDictionary<KogdaIgraIdentification, string> GameNames);
