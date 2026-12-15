namespace KogdaIgra.Domain.Authors;

/// <summary>
/// Имя автора, записанное текстом, без учётки на сайте (<c>ki_review.author_name</c>, <c>ki_photo.photo_author</c>).
/// </summary>
[TypedStringValue(MaxLength = int.MaxValue)]
public partial record AuthorName(string Value);

/// <summary>
/// Автор рецензии или фотоотчёта: либо пользователь сайта, либо просто имя.
/// </summary>
/// <remarks>
/// <para>
/// В БД — две nullable-колонки (<c>author_id</c> и <c>author_name</c>/<c>photo_author</c>), из которых
/// заполнена ровно одна. Ровно на этом PHP и падал (<see href="https://github.com/joinrpg/kogda-igra/issues/81">#81</see>):
/// для текстового автора <c>author_id</c> — <c>NULL</c>, а страница всё равно зовёт <c>get_user_by_id</c>.
/// Объединение делает «забыли проверить» ошибкой компиляции: <c>switch</c> обязан разобрать оба случая.
/// </para>
/// <para>
/// Это <c>union</c>, а не <c>closed record</c>: оба варианта — самостоятельные готовые типы,
/// оборачивать их в ещё один record незачем.
/// </para>
/// </remarks>
public union ContentAuthor(SiteUserIdentification, AuthorName);

/// <summary>Автор с уже известным отображаемым именем — для карточек и гридов.</summary>
/// <param name="DisplayName">Для пользователя — <c>users.username</c>, для текстового автора — само имя.</param>
public sealed record ResolvedAuthor(ContentAuthor Author, string DisplayName)
{
    public SiteUserIdentification? UserId => Author switch
    {
        SiteUserIdentification id => id,
        AuthorName => null,
    };

    /// <summary>
    /// Фотомодератору показывается ссылка «Исправить» — привязать текстового автора к учётке.
    /// </summary>
    public bool CanBeLinkedToUser => Author is AuthorName;
}
