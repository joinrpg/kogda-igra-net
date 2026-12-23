using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Repositories;
using Microsoft.Extensions.Caching.Memory;

namespace KogdaIgra.Portal.Components.Layout;

/// <summary>Регионы и годы для меню.</summary>
internal sealed record SiteMenuData(IReadOnlyList<MacroRegionInfo> Regions, IReadOnlyList<int> Years);

/// <summary>
/// Меню есть на каждой странице, включая 404, поэтому его данные кешируются: новый год появится в меню
/// с задержкой до <see cref="Lifetime"/>.
/// </summary>
internal sealed class SiteMenuDataProvider(IMemoryCache cache, IGeographyRepository geography, IGameRepository games)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public async Task<SiteMenuData> Get(CancellationToken ct)
    {
        if (cache.TryGetValue(typeof(SiteMenuData), out SiteMenuData? cached) && cached is not null)
        {
            return cached;
        }

        // PHP задумывал годы региона, но get_year_list получает его адрес («/msk/») вместо номера,
        // и intval превращает его в 0 — меню на всех страницах показывает годы всех регионов.
        var data = new SiteMenuData(await geography.GetMacroRegions(ct), await games.GetYears(region: null, ct));
        return cache.Set(typeof(SiteMenuData), data, Lifetime);
    }
}
