namespace KogdaIgra.CompatTests;

/// <summary>
/// Сайт, против которого гоняются compat-тесты, — единственная точка подмены цели: PHP-оригинал
/// (<see cref="PhpSiteUnderTest"/>) или порт (<see cref="PortalSiteUnderTest"/>). Здесь только то, чем цели
/// отличаются; общее для них — в <see cref="TestEnvironment"/>, а тесты работают с <see cref="SiteFixture"/>.
/// </summary>
internal interface ISiteUnderTest : IAsyncDisposable
{
    /// <summary>Поднимает сайт поверх готового окружения и возвращает его базовый адрес.</summary>
    Task<Uri> StartAsync(TestEnvironment environment);

    /// <summary>
    /// Заводит сессию засеянного пользователя в обход формы входа и возвращает значение заголовка <c>Cookie</c>.
    /// Обходного входа в самом сайте для этого быть не должно.
    /// </summary>
    Task<string> CreateSessionCookieAsync(int userId, CancellationToken cancellationToken);
}
