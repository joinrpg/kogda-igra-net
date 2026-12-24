using JoinRpg.Common.EntityFrameworkCore;
using JoinRpg.Common.WebInfrastructure.Auth;
using KogdaIgra.Dal.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using OpenIddict.Client;
using OpenIddict.Client.AspNetCore;

namespace KogdaIgra.Portal.Auth;

/// <summary>
/// Вход через id.joinrpg.ru (ADR 0003, раздел 5) поверх <c>AddJoinRpgAuthentication</c>. Включается секцией
/// <c>JoinRpgOidc</c>: без неё сайт работает, но войти на него нельзя.
/// </summary>
internal static class JoinRpgLogin
{
    private const string StartPath = "/login/joinrpg/";

    /// <summary>Адрес возврата с id.joinrpg.ru; зашит в общем пакете.</summary>
    private const string CallbackPath = "/signin-joinrpg";

    /// <summary>Страница «Не удалось войти», см. <c>Message.razor</c>.</summary>
    private const string RejectedPath = "/login/failed";

    public static bool IsJoinRpgLoginEnabled(this IConfiguration configuration)
        => configuration.GetSection("JoinRpgOidc").Exists();

    public static void AddJoinRpgLogin(this WebApplicationBuilder builder)
    {
        if (!builder.Services.AddJoinEfCoreDbContext<KogdaIgraAuthDbContext>(
            builder.Configuration,
            builder.Environment,
            KogdaIgraAuthDbContext.ConnectionStringName,
            KogdaIgraAuthDbContext.Configure))
        {
            throw new InvalidOperationException(
                $"Вход настроен, но не задана строка подключения ConnectionStrings:{KogdaIgraAuthDbContext.ConnectionStringName}");
        }

        // Без них сайт запустился бы, а каждый вход падал.
        foreach (var key in new[] { "ClientId", "ClientSecret" })
        {
            if (string.IsNullOrWhiteSpace(builder.Configuration.GetSection("JoinRpgOidc")[key]))
            {
                throw new InvalidOperationException($"Вход настроен не полностью: не задан JoinRpgOidc:{key}");
            }
        }

        builder.Services.AddJoinRpgAuthentication<KogdaIgraAuthDbContext>(builder.Configuration);
        _ = builder.Services.AddScoped<IJoinUserLoginHandler, SiteLoginHandler>();

        // Опубликованный пакет почту ещё не запрашивает (joinrpg-net#6687); убрать после его обновления.
        _ = builder.Services.PostConfigure<OpenIddictClientOptions>(options =>
        {
            foreach (var registration in options.Registrations)
            {
                _ = registration.Scopes.Add("email");
            }
        });

        _ = builder.Services.AddOptions<OpenIddictClientAspNetCoreOptions>().PostConfigure<IOptions<SiteOptions>>((options, site) =>
        {
            // Иначе на ошибку отвечает сам OpenIddict, текстом на английском. Первая настройка — про возврат
            // с сервера входа, вторая — про начало входа.
            options.EnableErrorPassthrough = true;
            options.EnableStatusCodePagesIntegration = true;

            if (site.Value.AllowHttpLogin)
            {
                options.DisableTransportSecurityRequirement = true;
                options.CookieBuilder.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.CookieBuilder.SameSite = SameSiteMode.Lax;
            }
        });
    }

    public static void MapJoinRpgLogin(this WebApplication app)
    {
        // Адрес PHP-версии: на него ведут меню и старые ссылки.
        _ = app.MapGet(StartPath, async (HttpContext context) =>
        {
            await context.ChallengeAsync(
                OpenIddictClientAspNetCoreDefaults.AuthenticationScheme,
                new AuthenticationProperties { RedirectUri = CallbackPath });

            // Сервер входа недоступен: OpenIddict не смог прочитать его описание.
            if (context.Response is { HasStarted: false, StatusCode: >= StatusCodes.Status400BadRequest })
            {
                app.Logger.LogWarning("Вход не начат: сервер входа недоступен или ответил ошибкой");
                context.Response.Redirect(RejectedPath);
            }
        });

        var endpoints = app.MapGroup("");
        _ = endpoints.AddEndpointFilter(async (context, next) =>
        {
            // Неудача — на главную, как в PHP. Об ошибке OpenIddict говорит статусом 400, поставленным ещё до
            // обработчика: сам обработчик при таком статусе не запустится, фреймворк сочтёт его ошибкой параметров.
            if (context.HttpContext.Response.StatusCode == StatusCodes.Status400BadRequest)
            {
                return Results.Redirect("/");
            }

            try
            {
                return await next(context) switch
                {
                    // Пакет на неудачу отвечает JSON с кодом 401.
                    ProblemHttpResult => Results.Redirect("/"),
                    // /login: начало входа с обработкой ошибок — одно, своё.
                    ChallengeHttpResult => Results.Redirect(StartPath),
                    var result => result,
                };
            }
            catch (LoginRejectedException e)
            {
                app.Logger.LogWarning(e, "Вход отклонён: {Reason}", e.Message);
                return Results.Redirect(RejectedPath);
            }
        });

        // /login, /signin-joinrpg, /logout
        endpoints.MapAuthEndpoints();
    }
}
