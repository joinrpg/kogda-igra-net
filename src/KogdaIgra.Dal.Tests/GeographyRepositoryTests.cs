using KogdaIgra.Domain.Geography;

namespace KogdaIgra.Dal.Tests;

[ClassDataSource<SeededDatabase>(Shared = SharedType.PerTestSession)]
public class GeographyRepositoryTests(SeededDatabase db)
{
    [Test]
    public async Task MacroRegionsSkipAllGamesPseudoRegion()
    {
        db.SkipIfUnavailable();

        var regions = await db.Geography.GetMacroRegions(CancellationToken.None);

        // ki_regions: 1 — «Все игры», 2 — «Северо-Запад» (/spb/).
        await Assert.That(regions.Select(r => (int)r.Id)).DoesNotContain(1);
        var northWest = regions.Single(r => (int)r.Id == 2);
        await Assert.That(northWest.Code).IsEqualTo("spb");
        await Assert.That(northWest.IsExperimental).IsFalse();
    }

    [Test]
    public async Task SubRegionKnowsItsMacroRegion()
    {
        db.SkipIfUnavailable();

        var regions = await db.Geography.GetRegions(CancellationToken.None);

        // В засеве субрегион 1 — Санкт-Петербург, регион 2.
        var spb = regions.Single(r => (int)r.Id == 1);
        await Assert.That((int)spb.MacroRegion).IsEqualTo(2);
    }

    [Test]
    public async Task PolygonsCarryKindAndRegion()
    {
        db.SkipIfUnavailable();

        var polygons = await db.Geography.GetPolygons(CancellationToken.None);

        var real = polygons.Single(p => p.Id == new PolygonIdentification(TestData.PolygonWithGames));
        await Assert.That(real.Kind).IsEqualTo(PolygonKind.Real);
        await Assert.That(real.Region).IsEqualTo(Region.Moskva);

        var meta = polygons.Single(p => p.Name == TestData.MetaPolygonName);
        await Assert.That(meta.Kind).IsEqualTo(PolygonKind.Meta);
    }

    [Test]
    public async Task UnknownPolygonIsAlwaysThere()
    {
        db.SkipIfUnavailable();

        var polygons = await db.Geography.GetPolygons(CancellationToken.None);

        // В засеве строки polygon_id = 0 нет, а в проде на «Неизвестен» стоит 1 947 игр: заглушка подставляется сама.
        var unknown = polygons.Single(p => p.IsUnknown);
        await Assert.That(unknown).IsEqualTo(Polygon.Unknown);
    }

    [Test]
    public async Task PolygonWithoutSubRegionIsReadWithoutRegion()
    {
        db.SkipIfUnavailable();

        var polygons = await db.Geography.GetPolygons(CancellationToken.None);

        var polygon = polygons.Single(p => p.Id == new PolygonIdentification(SeededDatabase.PolygonWithoutRegionId));
        await Assert.That(polygon.Region).IsNull();
        await Assert.That(polygon.Kind).IsEqualTo(PolygonKind.Real);
    }

    [Test]
    public async Task ConventionTypeIsRecognized()
    {
        db.SkipIfUnavailable();

        var types = await db.Geography.GetGameTypes(CancellationToken.None);

        var convention = types.Single(t => t.IsConvention);
        await Assert.That(convention.Name).IsEqualTo("Конвент");
        await Assert.That(convention.IsRealGame).IsFalse();
        await Assert.That(types.Single(t => t.Id == new GameTypeIdentification(1)).IsRealGame).IsTrue();
    }
}
