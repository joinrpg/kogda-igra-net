using System.Collections.Immutable;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Media;

namespace KogdaIgra.Domain.Users;

/// <summary>
/// Кто смотрит страницу. Все проверки прав PHP (<c>check_my_priv</c>, <c>check_username</c>) — здесь,
/// а Portal превращает их в политики авторизации.
/// </summary>
public closed record Viewer
{
    public sealed record Anonymous : Viewer;

    public sealed record SignedIn(SiteUserIdentification Id, ImmutableHashSet<Privilege> Privileges) : Viewer;

    public static Viewer Guest { get; } = new Anonymous();

    public bool Has(Privilege privilege) => this is SignedIn user && user.Privileges.Contains(privilege);

    public SiteUserIdentification? UserId => this switch
    {
        SignedIn user => user.Id,
        Anonymous => null,
    };

    /// <summary>Редактор календаря. В PHP это же значит <c>check_username()</c> — «свой» для скрытых данных.</summary>
    public bool IsGameEditor => Has(Privilege.EditGames);

    /// <summary>Скрытые игры видны только редакторам (<c>show_flags &amp;&amp; !check_username()</c>).</summary>
    public bool CanSee(GameVisibility visibility) => visibility == GameVisibility.Public || IsGameEditor;

    /// <summary>Скрытая почта мастеров видна только редакторам.</summary>
    public Email? VisibleEmail(GameDescription description, GameEditorialData editorial)
        => editorial.HideEmail && !IsGameEditor ? null : description.Email;

    /// <inheritdoc cref="VisibleEmail(GameDescription, GameEditorialData)"/>
    public Email? VisibleEmail(Calendar.GameRow row) => row.HideEmail && !IsGameEditor ? null : row.Email;

    /// <summary>
    /// Посетитель без прав редактора может только предложить новую игру — она уйдёт на модерацию.
    /// Это доступно и анониму.
    /// </summary>
    public bool CanEditExistingGames => IsGameEditor;

    public bool CanEditPolygons => Has(Privilege.EditPolygons);

    public bool CanManageUsers => Has(Privilege.UsersControl);

    /// <summary>
    /// Почта в профиле видна самому пользователю и администраторам пользователей. В PHP её видят все
    /// (joinrpg/kogda-igra#73).
    /// </summary>
    public Email? VisibleEmail(SiteUser user) => CanManageUsers || UserId == user.Id ? user.Email : null;

    /// <summary>Может ли добавлять фото вообще (<c>PHOTO</c> или <c>PHOTO_SELF</c>).</summary>
    public bool CanAddPhotos => Has(Privilege.Photo) || Has(Privilege.PhotoSelf);

    /// <summary>Правка фото (<c>media.php</c>): фотомодератор — любое, доверенный фотограф — своё.</summary>
    public bool CanEdit(Photo photo)
        => Has(Privilege.Photo)
            || (Has(Privilege.PhotoSelf) && photo.Author is SiteUserIdentification author && author == UserId);

    /// <summary>Ссылка «Исправить автора» — только фотомодератору и только для текстового автора.</summary>
    public bool CanLinkAuthor(ContentAuthor author) => Has(Privilege.Photo) && author is AuthorName;
}
