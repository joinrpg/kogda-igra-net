using System.Security.Cryptography;
using System.Text;

namespace KogdaIgra.CompatTests;

/// <summary>
/// Контракт страницы пользователя <c>/user/&lt;имя&gt;</c>.
/// Обратите внимание: в адресе стоит **имя**, а не числовой идентификатор —
/// <c>.htaccess</c> разворачивает путь в <c>?id=&lt;имя&gt;</c>, а PHP ищет
/// через <c>get_user_by_name()</c>. Страница открыта всем.
/// </summary>
[ClassDataSource<SiteFixture>(Shared = SharedType.PerTestSession)]
public class UserProfileTests(SiteFixture site)
{
    [Test]
    public async Task ProfileIsPublic()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync($"/user/{TestData.ModeratorUserName}");
        var document = SiteResponse.Parse(body);

        await Assert.That(SiteResponse.ContainsDatabaseError(body)).IsFalse();
        await Assert.That(document.Title)
            .IsEqualTo($"КогдаИгра: Пользователь {TestData.ModeratorUserName}");
    }

    [Test]
    public async Task ProfileShowsGrantedPrivileges()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var text = SiteResponse.Parse(
            await client.GetStringAsync($"/user/{TestData.ModeratorUserName}")).Body!.TextContent;

        // Выводится человекочитаемое описание права из справочника privs,
        // а не его код: «Редактор календаря» вместо EDIT_GAMES.
        await Assert.That(text).Contains("Редактор календаря");
    }

    [Test]
    [PhpOnly("почта скрыта от посторонних", "joinrpg/kogda-igra#73")]
    public async Task ProfileShowsEmailToAnonymousVisitor()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var body = await client.GetStringAsync($"/user/{TestData.ModeratorUserName}");

        // Зафиксировано как есть: адрес почты пользователя виден любому посетителю,
        // без входа и без каких-либо проверок прав (user/index.php печатает его
        // безусловно). Для игр такая настройка есть — hide_email, — а для
        // пользователей нет.
        await Assert.That(body).Contains("moderator@example.com");
    }

    /// <summary>
    /// Осознанное отличие порта, поэтому на PHP пропускается: там почту видят все, см. тест выше. Хеш почты
    /// в адресе аватара тоже её выдаёт.
    /// </summary>
    [Test]
    public async Task PortHidesEmailAndItsHashFromOthers()
    {
        site.SkipIfUnavailable();
        Skip.When(CurrentTarget.Value == CompatTarget.Php, "PHP показывает почту всем: joinrpg/kogda-igra#73");

        using var guest = site.CreateClient();
        using var editor = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        foreach (var (client, name, email) in new[]
        {
            (guest, TestData.ModeratorUserName, "moderator@example.com"),
            (editor, TestData.PlainUserName, "plain@example.com"),
        })
        {
            var body = await client.GetStringAsync($"/user/{name}");
            await Assert.That(body).DoesNotContain(email);
            await Assert.That(body).DoesNotContain(GetEmailHash(email));
        }
    }

    private static string GetEmailHash(string email)
        => Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(email)));

    [Test]
    public async Task UnknownUserRedirectsToHomePage()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient(followRedirects: false);
        using var response = await client.GetAsync("/user/такого-пользователя-нет");

        await Assert.That((int)response.StatusCode).IsEqualTo(302);
        await Assert.That(response.Headers.Location!.OriginalString).IsEqualTo("/");
    }

    [Test]
    public async Task EditFeedLinkIsShownOnlyToModerators()
    {
        site.SkipIfUnavailable();

        var feedLink = $"/lenta/user/{TestData.ModeratorUserId}";

        using var anonymous = site.CreateClient();
        var anonymousBody = await anonymous.GetStringAsync($"/user/{TestData.ModeratorUserName}");

        using var moderator = await site.CreateLoggedInClientAsync(TestData.ModeratorUserId);
        var moderatorBody = await moderator.GetStringAsync($"/user/{TestData.ModeratorUserName}");

        // Счётчик правок виден всем, а ссылка на ленту правок — только тем,
        // у кого есть право их смотреть.
        await Assert.That(moderatorBody).Contains(feedLink);
        await Assert.That(anonymousBody).DoesNotContain(feedLink);
    }

    [Test]
    public async Task ProfileCountsRecentEdits()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var text = SiteResponse.Parse(
            await client.GetStringAsync($"/user/{TestData.ModeratorUserName}")).Body!.TextContent;

        // У модератора засеяна одна свежая правка, поэтому блок со счётчиками
        // выводится (он появляется только при ненулевых счётчиках).
        await Assert.That(text).Contains("Правок в базе за 3 месяца");
    }

    /// <summary>Кому почта видна и в порте; кому не видна — <see cref="PortHidesEmailAndItsHashFromOthers"/>.</summary>
    [Test]
    [Arguments(TestData.ModeratorUserId)]
    [Arguments(TestData.AdminUserId)]
    public async Task EmailAndAvatarAreShownToOwnerAndUserAdministrator(int viewerId)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(viewerId);
        var document = SiteResponse.Parse(await client.GetStringAsync($"/user/{TestData.ModeratorUserName}"));

        await Assert.That(document.QuerySelector("a[href='mailto:moderator@example.com']")).IsNotNull();
        await Assert.That(document.QuerySelectorAll("img").Any(i => i.GetAttribute("src")!.Contains(
            $"gravatar.com/avatar/{GetEmailHash("moderator@example.com")}"))).IsTrue();
    }

    [Test]
    [Arguments(TestData.AdminUserId, true)]
    [Arguments(TestData.ModeratorUserId, false)]
    public async Task RightsButtonIsShownOnlyToUserAdministrator(int viewerId, bool expected)
    {
        site.SkipIfUnavailable();

        using var client = await site.CreateLoggedInClientAsync(viewerId);
        var body = await client.GetStringAsync($"/user/{TestData.PlainUserName}");

        await Assert.That(body.Contains($"/edit/users/{TestData.PlainUserId}")).IsEqualTo(expected);
    }

    /// <summary>Фото автора — со ссылкой на игру вместо имени автора.</summary>
    [Test]
    public async Task ProfileShowsPhotosWithTheirGames()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync($"/user/{TestData.ModeratorUserName}"));
        var photo = document.QuerySelectorAll(".photo_cell").Single();

        await Assert.That(photo.QuerySelector("a[href='https://example.com/фото-от-юзера']")).IsNotNull();
        await Assert.That(photo.QuerySelector($"a[href='/game/{TestData.Games.WithReviews}/']")!.TextContent)
            .IsEqualTo(TestData.WithReviewsGameName);
        await Assert.That(photo.TextContent).Contains(" к игре ");
        await Assert.That(photo.TextContent).DoesNotContain(" от ");
    }

    [Test]
    public async Task ProfileLinksToLiveJournal()
    {
        site.SkipIfUnavailable();

        using var client = site.CreateClient();
        var document = SiteResponse.Parse(await client.GetStringAsync($"/user/{TestData.PlainUserName}"));

        await Assert.That(document.QuerySelector($"a[href='http://{TestData.PlainUserName}.livejournal.com/profile']")).IsNotNull();
        await Assert.That(document.Body!.TextContent).Contains("Был в последний раз");
        await Assert.That(document.Body!.TextContent).DoesNotContain("Правок в базе");
    }
}
