using JoinRpg.Common.WebInfrastructure;
using KogdaIgra.Dal;
using KogdaIgra.Portal.Components;

const string appName = "KogdaIgra.Portal";

var builder = WebApplication.CreateBuilder(args);

// Serilog, OpenTelemetry, forwarded headers, редирект на https, health checks, robots.txt
builder.AddJoinWebPlatform(
    appName,
    dataProtectionConnectionStringName: "DataProtection",
    telemetryServiceNames: [appName]);

builder.Services.AddKogdaIgraDal(builder.Configuration, builder.Environment);

builder.Services.AddRazorComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseErrorPageReExecuteAsGet();
}

app.UseOpenTelemetryPrometheusScrapingEndpoint();
app.UseJoinRequestLogging();

app.UseRequestLocalization("ru-RU");
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>();
app.MapJoinHealthChecks();

app.Run();
