using System.Text.Encodings.Web;
using System.Text.Unicode;
using JoinRpg.Common.WebInfrastructure;
using KogdaIgra.Dal;
using KogdaIgra.Portal;
using KogdaIgra.Portal.Api;
using KogdaIgra.Portal.Auth;
using KogdaIgra.Portal.Components;
using KogdaIgra.Portal.Components.Layout;

const string appName = "KogdaIgra.Portal";

var builder = WebApplication.CreateBuilder(args);

// Serilog, OpenTelemetry, forwarded headers, редирект на https, health checks, robots.txt
builder.AddJoinWebPlatform(
    appName,
    dataProtectionConnectionStringName: "DataProtection",
    telemetryServiceNames: [appName]);

builder.Services.AddKogdaIgraDal(builder.Configuration, builder.Environment);

builder.Services.AddSiteAuth();

builder.Services.AddOptions<SiteOptions>().BindConfiguration("Site");
builder.Services.AddMemoryCache();
builder.Services.AddTransient<SiteMenuDataProvider>();

builder.Services.AddRazorComponents();

// По умолчанию кириллица уходит в HTML кодами вида &#x41A; — страницы в разы больше и нечитаемы.
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
}

// Ненайденный адрес показывает страницу /404 с тем же статусом.
app.UseStatusCodePagesWithReExecute("/{0}", createScopeForStatusCodePages: true);
app.UseErrorPageReExecuteAsGet();

// Повторный запуск выбирает маршрут ещё по исходному методу, и на POST страница ошибки не находится.
// Поэтому маршрут выбирается заново, уже по GET. На обычный запрос это не влияет: маршрута у него ещё нет.
app.Use((context, next) =>
{
    context.SetEndpoint(null);
    return next(context);
});
app.UseRouting();

app.UseOpenTelemetryPrometheusScrapingEndpoint();
app.UseJoinRequestLogging();
app.UseLegacyDomainRedirects();

app.UseRequestLocalization("ru-RU");
app.UseAuthentication();
app.UseNoStoreForSignedIn();
app.UseAuthorization();
app.UseAntiforgery();

app.MapSiteAuth();
app.MapStaticAssets();
app.MapRazorComponents<App>();
app.MapLegacyUrls();
app.MapSearch();
app.MapUserAdmin();
app.MapContentForms();
app.MapPolygonAdmin();
app.MapApi();
app.MapExcelExport();
app.MapJoinHealthChecks();

// Без этого POST на неизвестный адрес получает 405, а не 404.
app.MapFallback("{**path}", () => Results.NotFound());

app.Run();
