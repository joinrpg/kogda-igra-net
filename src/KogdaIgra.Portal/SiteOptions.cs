namespace KogdaIgra.Portal;

/// <summary>Настройки сайта (секция <c>Site</c>) — то, что в PHP лежит в <c>common/config.php</c>.</summary>
public sealed class SiteOptions
{
    /// <summary>Публичный адрес без схемы (<c>SITENAME_HOST</c>).</summary>
    public string Host { get; set; } = "kogda-igra.ru";

    /// <summary>Почта редакции. Если не задана, собирается из <see cref="Host"/>, как в PHP.</summary>
    public string? EditorsEmail { get; set; }

    /// <summary>
    /// Объявление над меню (<c>SITE_BANNER</c>). Может начинаться с уровня: <c>INFO:</c>, <c>WARN:</c>, <c>DANGER:</c>.
    /// </summary>
    public string? Banner { get; set; }

    /// <summary>Счётчик Яндекс.Метрики. Не задан — счётчика на страницах нет.</summary>
    public int? YandexMetrikaId { get; set; }

    /// <summary>Приложение ВКонтакте для кнопки «Нравится» на странице игры. Не задано — кнопки нет.</summary>
    public int? VkAppId { get; set; }

    /// <summary>Разрешить вход по http, без Secure у cookie входа. Только для тестов и локального запуска.</summary>
    public bool AllowHttpLogin { get; set; }

    public string GetEditorsEmail() => string.IsNullOrWhiteSpace(EditorsEmail) ? $"rpg@{Host}" : EditorsEmail;
}
