using Microsoft.EntityFrameworkCore.Design;

namespace KogdaIgra.Dal.Auth;

/// <summary>
/// Служебные таблицы OpenIddict (незавершённые входы). База отдельная от основной: ту схему порт не меняет,
/// пока ею пользуется PHP-версия (ADR 0003, раздел 5).
/// </summary>
public sealed class KogdaIgraAuthDbContext(DbContextOptions<KogdaIgraAuthDbContext> options) : DbContext(options)
{
    public const string ConnectionStringName = "KogdaIgraAuth";

    /// <summary>Общая часть настройки для портала и мигратора: без неё в модели не будет таблиц OpenIddict.</summary>
    public static void Configure(DbContextOptionsBuilder options) => options.UseOpenIddict();

    /// <summary>Только для <c>dotnet ef migrations</c>: к базе он при этом не подключается.</summary>
    internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<KogdaIgraAuthDbContext>
    {
        public KogdaIgraAuthDbContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<KogdaIgraAuthDbContext>().UseNpgsql("Host=design-time");
            Configure(options);
            return new KogdaIgraAuthDbContext(options.Options);
        }
    }
}
