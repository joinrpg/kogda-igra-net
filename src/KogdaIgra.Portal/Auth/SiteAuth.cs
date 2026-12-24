using KogdaIgra.Domain.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace KogdaIgra.Portal.Auth;

/// <summary>
/// Сессия в cookie и политики по привилегиям (ADR 0003, раздел 5). Имя политики — имя <see cref="Privilege"/>:
/// <c>[Authorize(Policy = nameof(Privilege.EditGames))]</c> вместо <c>if (!check_edit_priv()) return_to_main();</c>.
/// </summary>
internal static class SiteAuth
{
    /// <summary>Как у сессии PHP-версии (<c>session_set_cookie_params</c>).</summary>
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

    public static void AddSiteAuth(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        _ = services.AddHttpContextAccessor();
        _ = services.AddScoped<CurrentUser>();
        _ = services.AddScoped<IAuthorizationHandler, PrivilegeHandler>();

        // Общий пакет регистрирует cookie-схему вместе со входом, а второй раз её добавить нельзя.
        if (builder.Configuration.IsJoinRpgLoginEnabled())
        {
            builder.AddJoinRpgLogin();
        }
        else
        {
            _ = services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        }

        _ = services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
        {
            // Без продления, как в PHP: иначе украденная cookie действовала бы бессрочно.
            options.ExpireTimeSpan = SessionLifetime;
            options.SlidingExpiration = false;
            options.Cookie.MaxAge = SessionLifetime;

            // Нет прав или не вошёл — редирект на главную, как return_to_main().
            options.Events.OnRedirectToLogin = RedirectToMain;
            options.Events.OnRedirectToAccessDenied = RedirectToMain;
        });

        var authorization = services.AddAuthorizationBuilder();
        foreach (var privilege in Enum.GetValues<Privilege>())
        {
            _ = authorization.AddPolicy($"{privilege}", policy => policy.AddRequirements(new PrivilegeRequirement(privilege)));
        }
    }

    /// <summary>
    /// Страницы вошедшего браузер не хранит, как при <c>session_start()</c>: иначе после выхода кнопка «Назад»
    /// показала бы скрытые данные. Статика ставит свой заголовок сама.
    /// </summary>
    public static void UseNoStoreForSignedIn(this WebApplication app)
        => app.Use((context, next) =>
        {
            if (context.User.FindSiteUserId() is not null)
            {
                context.Response.Headers.CacheControl = "no-store";
            }

            return next(context);
        });

    public static void MapSiteAuth(this WebApplication app)
    {
        if (app.Configuration.IsJoinRpgLoginEnabled())
        {
            app.MapJoinRpgLogin();
            return;
        }

        app.Logger.LogWarning("Вход выключен: не задана секция JoinRpgOidc");
        _ = app.MapGet("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/");
        });
    }

    private static Task RedirectToMain(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.Redirect("/");
        return Task.CompletedTask;
    }

    private sealed record PrivilegeRequirement(Privilege Privilege) : IAuthorizationRequirement;

    private sealed class PrivilegeHandler(CurrentUser currentUser) : AuthorizationHandler<PrivilegeRequirement>
    {
        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PrivilegeRequirement requirement)
        {
            if ((await currentUser.GetViewer()).Has(requirement.Privilege))
            {
                context.Succeed(requirement);
            }
        }
    }
}
