namespace KogdaIgra.Domain.Users;

/// <summary>
/// Привилегия пользователя. Значения совпадают с <c>privs.id</c>.
/// </summary>
public enum Privilege
{
    /// <summary>Мёртвая привилегия эпохи bastilia (<c>hidden_flag = 1</c>), кодом не проверяется.</summary>
    [Obsolete("Наследие bastilia, кодом не проверяется")]
    BastiliaNews = 1,

    /// <summary>«Администратор пользователей»: раздаёт права, правит почту.</summary>
    UsersControl = 2,

    /// <summary>Мёртвая привилегия (<c>hidden_flag = 1</c>): скрытые игры смотрит <see cref="EditGames"/>, а не она.</summary>
    [Obsolete("Кодом не проверяется: скрытые игры видит EditGames")]
    ViewSpbGames = 3,

    /// <summary>«Редактор календаря».</summary>
    EditGames = 4,

    /// <summary>«Редактор полигонов».</summary>
    EditPolygons = 5,

    /// <summary>«Фотомодератор»: правит любые фото.</summary>
    Photo = 6,

    /// <summary>«Доверенный фотограф»: добавляет и правит свои фото.</summary>
    PhotoSelf = 7,
}

public static class PrivilegeRules
{
    extension(Privilege privilege)
    {
        /// <summary>Описание для UI (<c>privs.desc</c>).</summary>
        public string DisplayName => privilege switch
        {
#pragma warning disable CS0618 // устаревшие значения тоже нужно уметь показать
            Privilege.BastiliaNews => "Новости на Бастилии",
            Privilege.ViewSpbGames => "Приватные игры в СПБ",
#pragma warning restore CS0618
            Privilege.UsersControl => "Администратор пользователей",
            Privilege.EditGames => "Редактор календаря",
            Privilege.EditPolygons => "Редактор полигонов",
            Privilege.Photo => "Фотомодератор",
            Privilege.PhotoSelf => "Доверенный фотограф",
            _ => throw new ArgumentOutOfRangeException(nameof(privilege), privilege, null),
        };

        /// <summary><c>privs.hidden_flag</c>: не показывать в отчёте о правах.</summary>
#pragma warning disable CS0618
        public bool IsHidden => privilege is Privilege.BastiliaNews or Privilege.ViewSpbGames;
#pragma warning restore CS0618
    }
}
