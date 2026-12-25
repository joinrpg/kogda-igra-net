using JoinRpg.Common.EntityFrameworkCore;
using KogdaIgra.Dal.Repositories;
using KogdaIgra.Domain.Calendar;
using KogdaIgra.Domain.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace KogdaIgra.Dal;

public static class Registration
{
    /// <summary>Имя строки подключения к основной БД (общей с PHP-версией).</summary>
    public const string ConnectionStringName = "KogdaIgra";

    /// <summary>
    /// Регистрирует контекст (через <c>AddJoinEfCoreDbContext</c>, как в bastilia-rating) и репозитории.
    /// Репозитории открывают короткоживущий контекст из фабрики на каждую операцию.
    /// </summary>
    public static IServiceCollection AddKogdaIgraDal(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        // Без строки подключения контекст не регистрируется, а вместе с ним и health check:
        // приложение стартовало бы «здоровым» и падало на первом же запросе к базе.
        if (!services.AddJoinEfCoreDbContext<KogdaIgraDbContext>(configuration, environment, ConnectionStringName))
        {
            throw new InvalidOperationException($"Не задана строка подключения ConnectionStrings:{ConnectionStringName}");
        }

        services.AddScoped<IDbContextFactory<KogdaIgraDbContext>, ScopedDbContextFactory>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<CalendarClock>();

        services.AddTransient<IGameRepository, GameRepository>();
        services.AddTransient<IGeographyRepository, GeographyRepository>();
        services.AddTransient<IReviewRepository, ReviewRepository>();
        services.AddTransient<IPhotoRepository, PhotoRepository>();
        services.AddTransient<IUserRepository, UserRepository>();
        services.AddTransient<IUpdateLogRepository, UpdateLogRepository>();
        return services;
    }

    /// <summary>Фабрика поверх опций, зарегистрированных <c>AddJoinEfCoreDbContext</c> (так же в bastilia-rating).</summary>
    private sealed class ScopedDbContextFactory(DbContextOptions<KogdaIgraDbContext> options) : IDbContextFactory<KogdaIgraDbContext>
    {
        public KogdaIgraDbContext CreateDbContext() => new(options);
    }
}
