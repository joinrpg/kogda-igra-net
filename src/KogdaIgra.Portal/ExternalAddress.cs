namespace KogdaIgra.Portal;

/// <summary>Адреса чужих сайтов из базы — рецензии и фото. Их вводили люди, поэтому им нельзя верить на слово.</summary>
internal static class ExternalAddress
{
    /// <summary>Полный адрес <c>http</c> или <c>https</c>.</summary>
    public static bool IsWeb(string? address)
        => Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Дописывает <c>http://</c> адресу без схемы (<c>format_site_link</c>). Схема — только в начале: адрес внутри
    /// параметра («vk.com/away.php?to=https://…») ею не считается.
    /// </summary>
    public static string WithScheme(string address)
    {
        var trimmed = address.Trim();
        var separator = trimmed.IndexOf("://", StringComparison.Ordinal);
        return separator > 0 && Uri.CheckSchemeName(trimmed[..separator]) ? trimmed : $"http://{trimmed}";
    }
}
