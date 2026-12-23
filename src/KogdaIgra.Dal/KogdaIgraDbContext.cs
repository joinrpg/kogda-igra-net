using JoinRpg.Common.EntityFrameworkCore;
using KogdaIgra.Dal.Entities;

namespace KogdaIgra.Dal;

/// <summary>
/// Контекст над легаси-схемой <c>ki_*</c>, общей с PHP-версией. Схему он не создаёт и не меняет
/// (ADR 0003, раздел 9): базовая миграция появится вместе с мигратором.
/// </summary>
/// <remarks>
/// Внешних ключей в БД нет — связи ниже описаны только для навигации в запросах.
/// Таблицы <c>news</c>, <c>news_tags</c>, <c>tags</c>, <c>old_games</c> и <c>ki_zayavka_allrpg</c> мертвы и не
/// отображаются (вопросы 40, 45).
/// <para>
/// Сам контекст публичный — его тип нужен композиции и мигратору; сущности и <c>DbSet</c> — internal, чтобы
/// легаси-схема не протекала за пределы Dal (ADR 0003, раздел 2): снаружи только доменные типы из репозиториев.
/// </para>
/// </remarks>
public class KogdaIgraDbContext(DbContextOptions<KogdaIgraDbContext> options) : DbContext(options)
{
    internal DbSet<KiGame> Games => Set<KiGame>();

    internal DbSet<KiGameDate> GameDates => Set<KiGameDate>();

    internal DbSet<KiGameType> GameTypes => Set<KiGameType>();

    internal DbSet<KiPolygon> Polygons => Set<KiPolygon>();

    internal DbSet<KiRegion> Regions => Set<KiRegion>();

    internal DbSet<KiSubRegion> SubRegions => Set<KiSubRegion>();

    internal DbSet<KiReview> Reviews => Set<KiReview>();

    internal DbSet<KiPhoto> Photos => Set<KiPhoto>();

    internal DbSet<KiUpdate> Updates => Set<KiUpdate>();

    internal DbSet<KiAddUri> AddUris => Set<KiAddUri>();

    internal DbSet<KiYearsCache> YearsCache => Set<KiYearsCache>();

    internal DbSet<User> Users => Set<User>();

    internal DbSet<UserPriv> UserPrivs => Set<UserPriv>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<KiGame>(entity =>
        {
            entity.HasKey(g => g.Id);
            entity.HasMany(g => g.Dates).WithOne(d => d.Game).HasForeignKey(d => d.GameId);
            entity.HasMany(g => g.Updates).WithOne(u => u.Game).HasForeignKey(u => u.GameId);
        });

        modelBuilder.Entity<KiGameDate>().HasKey(d => d.GameDateId);
        modelBuilder.Entity<KiGameType>().HasKey(t => t.GameTypeId);
        modelBuilder.Entity<KiPolygon>().HasKey(p => p.PolygonId);
        modelBuilder.Entity<KiRegion>().HasKey(r => r.RegionId);
        modelBuilder.Entity<KiSubRegion>().HasKey(r => r.SubRegionId);

        modelBuilder.Entity<KiReview>(entity =>
        {
            entity.HasKey(r => r.ReviewId);
            entity.HasOne(r => r.Author).WithMany().HasForeignKey(r => r.AuthorId);
        });

        modelBuilder.Entity<KiPhoto>(entity =>
        {
            entity.HasKey(p => p.PhotoId);
            entity.HasOne(p => p.Author).WithMany().HasForeignKey(p => p.AuthorId);
        });

        modelBuilder.Entity<KiUpdate>().HasKey(u => u.KiUpdateId);
        modelBuilder.Entity<KiAddUri>().HasKey(a => a.AddUriId);
        modelBuilder.Entity<KiYearsCache>().HasNoKey();

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.UserId);
            entity.HasMany(u => u.Privileges).WithOne().HasForeignKey(p => p.Uid);
        });

        modelBuilder.Entity<UserPriv>().HasKey(p => new { p.Uid, p.Pid });

        // Ключи выдают последовательности (bigint + DEFAULT nextval), а не identity-колонки.
        modelBuilder.EntityIdsSetValueGeneratedOnAdd();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Колонки ключей — bigint, а типизированные id — int (см. Ids/Identifications.cs в домене):
        // Npgsql читает bigint в int с проверкой переполнения, значения далеко от предела.
        // Регистрация обязана быть здесь, до построения модели, иначе EF примет id за навигацию.
        configurationBuilder.Properties<KogdaIgraIdentification>().HaveEntityIdValueConversion<KogdaIgraIdentification, int>();
        configurationBuilder.Properties<SiteUserIdentification>().HaveEntityIdValueConversion<SiteUserIdentification, int>();
        configurationBuilder.Properties<GameTypeIdentification>().HaveEntityIdValueConversion<GameTypeIdentification, int>();
        configurationBuilder.Properties<PolygonIdentification>().HaveEntityIdValueConversion<PolygonIdentification, int>();
        configurationBuilder.Properties<ReviewIdentification>().HaveEntityIdValueConversion<ReviewIdentification, int>();
        configurationBuilder.Properties<PhotoIdentification>().HaveEntityIdValueConversion<PhotoIdentification, int>();
        configurationBuilder.Properties<UpdateLogEntryIdentification>().HaveEntityIdValueConversion<UpdateLogEntryIdentification, int>();
        configurationBuilder.Properties<GameSuggestionIdentification>().HaveEntityIdValueConversion<GameSuggestionIdentification, int>();
        configurationBuilder.Properties<AllrpgEventIdentification>().HaveEntityIdValueConversion<AllrpgEventIdentification, int>();
    }
}
