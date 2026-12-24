namespace KogdaIgra.Portal;

/// <summary>Адреса чужих сайтов из базы — рецензии и фото. Их вводили люди, поэтому им нельзя верить на слово.</summary>
internal static class ExternalAddress
{
    /// <summary>Полный адрес <c>http</c> или <c>https</c>.</summary>
    public static bool IsWeb(string? address)
        => Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
