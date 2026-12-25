using KogdaIgra.Domain.Users;

namespace KogdaIgra.Domain.Tests;

/// <summary>Что видно в чужом профиле. Осознанное отличие от <c>user/index.php</c>: там почту видят все (kogda-igra#73).</summary>
public class ViewerTests
{
    private static readonly SiteUser Owner = new(
        new SiteUserIdentification(1), "owner", new Email("owner@example.com"), LastVisit: null, CreatedOn: null, []);

    [Test]
    public async Task ProfileEmailIsVisibleToOwnerAndUserAdministrator()
    {
        await Assert.That(new Viewer.SignedIn(Owner.Id, []).VisibleEmail(Owner)).IsEqualTo(Owner.Email);
        await Assert.That(new Viewer.SignedIn(new SiteUserIdentification(2), [Privilege.UsersControl]).VisibleEmail(Owner))
            .IsEqualTo(Owner.Email);
    }

    [Test]
    public async Task ProfileEmailIsHiddenFromOthers()
    {
        await Assert.That(Viewer.Guest.VisibleEmail(Owner)).IsNull();
        await Assert.That(new Viewer.SignedIn(new SiteUserIdentification(2), [Privilege.EditGames]).VisibleEmail(Owner)).IsNull();
    }
}
