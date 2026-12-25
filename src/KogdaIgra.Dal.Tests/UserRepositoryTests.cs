using KogdaIgra.Dal.Entities;
using KogdaIgra.Dal.Repositories;
using KogdaIgra.Domain.Users;

namespace KogdaIgra.Dal.Tests;

/// <summary>Учётки и права: <c>user_funcs.php</c>.</summary>
[ClassDataSource<SeededDatabase>(Shared = SharedType.PerTestSession)]
public class UserRepositoryTests(SeededDatabase db)
{
    [Test]
    [Arguments(TestData.ModeratorUserId, Privilege.EditGames)]
    [Arguments(TestData.AdminUserId, Privilege.UsersControl)]
    [Arguments(TestData.PolygonEditorUserId, Privilege.EditPolygons)]
    [Arguments(TestData.PhotoModeratorUserId, Privilege.Photo)]
    public async Task UserIsReadWithOwnPrivilegesOnly(int userId, Privilege expected)
    {
        db.SkipIfUnavailable();

        var user = await db.Users.Get(new SiteUserIdentification(userId), CancellationToken.None);

        await Assert.That(user!.Privileges.Single()).IsEqualTo(expected);
    }

    [Test]
    public async Task UserWithoutPrivilegesIsReadToo()
    {
        db.SkipIfUnavailable();

        var user = await db.Users.FindByName(TestData.PlainUserName, CancellationToken.None);

        await Assert.That(user!.Id.Value).IsEqualTo(TestData.PlainUserId);
        await Assert.That(user.Privileges.IsEmpty).IsTrue();
    }

    [Test]
    [Arguments("moderator@example.com")]
    [Arguments("Moderator@Example.COM")]
    public async Task EmailIsMatchedIgnoringCase(string email)
    {
        db.SkipIfUnavailable();

        var user = await db.Users.FindByEmail(new Email(email), CancellationToken.None);

        await Assert.That(user!.Id.Value).IsEqualTo(TestData.ModeratorUserId);
    }

    /// <summary>В PHP адрес — шаблон <c>ILIKE</c>, и такой вход открыл бы учётку модератора.</summary>
    [Test]
    public async Task UnderscoreInEmailIsNotWildcard()
    {
        db.SkipIfUnavailable();

        await Assert.That(await db.Users.FindByEmail(new Email("moderato_@example.com"), CancellationToken.None)).IsNull();
    }

    [Test]
    public async Task EmailSharedByTwoAccountsIsError()
    {
        db.SkipIfUnavailable();

        await Assert.That(async () => await db.Users.FindByEmail(new Email(SeededDatabase.SharedEmail), CancellationToken.None))
            .Throws<InvalidDataException>();
    }

    /// <summary>Первый вход заводит учётку с почтой вместо имени и без прав, как <c>try_login_user_by_email</c>.</summary>
    [Test]
    public async Task FirstSignInCreatesAccountAndNextOneReusesIt()
    {
        db.SkipIfUnavailable();

        var created = await db.Users.SignIn(new Email("first-visit@example.com"), CancellationToken.None);
        var again = await db.Users.SignIn(new Email("First-Visit@example.com"), CancellationToken.None);

        await Assert.That(created.Username).IsEqualTo("first-visit@example.com");
        await Assert.That(created.Privileges.IsEmpty).IsTrue();
        await Assert.That(created.CreatedOn).IsNotNull();
        await Assert.That(again.Id).IsEqualTo(created.Id);
        await Assert.That(again.LastVisit!.Value).IsGreaterThan(created.LastVisit!.Value);
    }

    [Test]
    public async Task SimultaneousFirstSignInsCreateOneAccount()
    {
        db.SkipIfUnavailable();

        var email = new Email("impatient@example.com");
        var users = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => db.Users.SignIn(email, CancellationToken.None)));

        await Assert.That(users.Select(u => u.Id).Distinct().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task SignInWithSharedEmailIsError()
    {
        db.SkipIfUnavailable();

        await Assert.That(async () => await db.Users.SignIn(new Email(SeededDatabase.SharedEmail), CancellationToken.None))
            .Throws<InvalidDataException>();
    }

    [Test]
    public async Task PrivilegesAreGrantedAndRevoked()
    {
        db.SkipIfUnavailable();

        var user = await db.Users.GetOrCreateByEmail(new Email("privileged@example.com"), CancellationToken.None);
        await db.Users.Grant(user.Id, Privilege.Photo, CancellationToken.None);
        await db.Users.Grant(user.Id, Privilege.Photo, CancellationToken.None);
        await db.Users.Grant(user.Id, Privilege.EditGames, CancellationToken.None);
        await db.Users.Revoke(user.Id, Privilege.EditGames, CancellationToken.None);

        var reloaded = await db.Users.Get(user.Id, CancellationToken.None);
        await Assert.That(reloaded!.Privileges).IsEquivalentTo([Privilege.Photo]);
        await Assert.That(reloaded.LastVisit).IsNull();
    }

    [Test]
    public async Task OldestOfAccountsWithSharedEmailIsOpenedForAdministrator()
    {
        db.SkipIfUnavailable();

        var user = await db.Users.GetOrCreateByEmail(new Email(SeededDatabase.SharedEmail), CancellationToken.None);

        await Assert.That(user.Username).IsEqualTo("shared-first");
    }

    [Test]
    public async Task EmailIsChangedUnlessTakenByAnotherUser()
    {
        db.SkipIfUnavailable();

        var user = await db.Users.GetOrCreateByEmail(new Email("before@example.com"), CancellationToken.None);

        await Assert.That(await db.Users.TryChangeEmail(user.Id, new Email("MODERATOR@example.com"), CancellationToken.None)).IsFalse();
        await Assert.That(await db.Users.TryChangeEmail(user.Id, new Email("after@example.com"), CancellationToken.None)).IsTrue();
        await Assert.That(await db.Users.TryChangeEmail(user.Id, new Email("After@example.com"), CancellationToken.None)).IsTrue();

        await Assert.That((await db.Users.Get(user.Id, CancellationToken.None))!.Email).IsEqualTo(new Email("After@example.com"));
    }

    [Test]
    public async Task ProfileHasActivityAndContentWithGameNames()
    {
        db.SkipIfUnavailable();

        var profile = await db.Users.FindProfile(TestData.ModeratorUserName, CancellationToken.None);

        await Assert.That(profile!.UpdateCount).IsGreaterThan(0);
        await Assert.That(profile.NewGamesCount).IsEqualTo(0);
        await Assert.That(profile.Reviews).IsEmpty();
        await Assert.That(profile.GameNames[profile.Media.Single().Photo.GameId]).IsEqualTo(TestData.WithReviewsGameName);
        await Assert.That(await db.Users.FindProfile("нет такого", CancellationToken.None)).IsNull();
    }

    /// <summary>Без базы: такая строка в общем засеве уронила бы <c>GetAll</c> соседнему тесту.</summary>
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" ")]
    public async Task AccountWithoutNameIsError(string? username)
    {
        var user = new User { UserId = new SiteUserIdentification(1), Username = username };

        await Assert.That(() => UserRepository.ToSiteUser(user)).Throws<InvalidDataException>();
    }

    [Test]
    public async Task UnknownUserIsNull()
    {
        db.SkipIfUnavailable();

        await Assert.That(await db.Users.Get(new SiteUserIdentification(999999), CancellationToken.None)).IsNull();
        await Assert.That(await db.Users.FindByEmail(new Email("nobody@example.com"), CancellationToken.None)).IsNull();
    }

    [Test]
    public async Task AllUsersAreOrderedByName()
    {
        db.SkipIfUnavailable();

        var names = (await db.Users.GetAll(CancellationToken.None))
            .Select(u => u.Username)
            .Where(n => n.StartsWith("test", StringComparison.Ordinal));

        await Assert.That(string.Join(",", names)).IsEqualTo("testadmin,testmoderator,testphoto,testplain,testpolygons");
    }
}
