using System.Collections.Immutable;

namespace KogdaIgra.Domain.Users;

/// <summary>Пользователь сайта (<c>users</c>).</summary>
/// <param name="Username">
/// <c>username</c>. Исторически — имя в ЖЖ; у вошедших через joinrpg.ru — адрес почты;
/// у авторов рецензий и фото, заведённых по имени (<c>get_user_id_from_name</c>), — просто имя.
/// </param>
/// <param name="Email">Почта; по ней сопоставляется вход через joinrpg.ru. У «авторов по имени» её нет.</param>
/// <param name="LastVisit"><c>lastvisit</c>; <see langword="null"/> — ни разу не входил.</param>
/// <param name="CreatedOn"><c>create_date</c>.</param>
/// <param name="Privileges">Права из <c>user_privs</c>, включая скрытые мёртвые.</param>
public sealed record SiteUser(
    SiteUserIdentification Id,
    string Username,
    Email? Email,
    DateTimeOffset? LastVisit,
    DateOnly? CreatedOn,
    ImmutableHashSet<Privilege> Privileges)
{
    /// <summary>
    /// Учётка-заглушка: заведена PHP, чтобы привязать к ней рецензии и фото, но войти в неё нельзя —
    /// нет почты, а вход сопоставляется по почте. Порт новых заглушек не заводит (вопрос 38), но старые
    /// в данных остаются.
    /// </summary>
    public bool IsPlaceholder => Email is null;

    public bool Has(Privilege privilege) => Privileges.Contains(privilege);
}
