using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Geography;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Portal.Auth;
using KogdaIgra.Portal.Components.Calendar;
using KogdaIgra.Portal.Components.Layout;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace KogdaIgra.Portal;

/// <summary>
/// Календарь за год для Excel (<c>data/export/excel/index.php</c>). На деле это HTML-таблица, которую
/// Excel умеет открывать.
/// </summary>
internal static class ExcelExport
{
    private static readonly string[] Methods = [HttpMethods.Get, HttpMethods.Head];

    public static void MapExcelExport(this WebApplication app)
    {
        _ = app.MapMethods("/data/export/excel", Methods, Export);
        _ = app.MapMethods("/data/export/excel/index.php", Methods, Export);
    }

    private static async Task<IResult> Export(
        HttpRequest request,
        HttpResponse response,
        SiteMenuDataProvider menuData,
        IGameRepository games,
        CalendarClock clock,
        CurrentUser currentUser,
        CancellationToken ct)
    {
        int year;
        switch (CalendarAddress.ParseYear(request.Query["year"], clock.CurrentYear))
        {
            case YearResult.Valid(var validYear):
                year = validYear;
                break;
            case YearResult.OutOfRange:
                return Results.Redirect("/");
            default:
                return Results.NotFound();
        }

        var regions = (await menuData.Get(ct)).Regions;
        var region = CalendarAddress.FindRegion(regions, request.Query["region_name"])
            ?? CalendarAddress.FindRegionById(regions, request.Query["region"]);
        var filter = region is null ? RegionFilter.All : new RegionFilter.SingleRegion(region.Id);
        var rows = await games.List(new GameListQuery.MainCalendar(new CalendarQuery(year, filter)), ct);

        // Имя файла по-русски: SetHttpFileName кодирует его так, как это понимают браузеры.
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName($"{region?.Name ?? "Все игры"} {year}.xls");
        response.Headers.ContentDisposition = disposition.ToString();

        return new RazorComponentResult<ExcelCalendar>(new { Games = rows, Viewer = await currentUser.GetViewer() })
        {
            ContentType = "application/vnd.ms-excel; charset=utf-8",
        };
    }
}
