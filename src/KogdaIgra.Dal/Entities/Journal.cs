namespace KogdaIgra.Dal.Entities;

/// <summary>
/// Строка <c>ki_updates</c> — запись журнала. <c>user_id = 0</c> — аноним. Объект записи — одна-две
/// nullable-колонки из <c>game_id</c>, <c>polygon_id</c>, <c>photo_id</c>, <c>review_id</c>,
/// <c>updated_user_id</c>, <c>add_uri_id</c>.
/// </summary>
[Table("ki_updates")]
internal class KiUpdate
{
    [Column("ki_update_id")]
    public UpdateLogEntryIdentification KiUpdateId { get; set; } = null!;

    [Column("ki_update_type_id")]
    public long? KiUpdateTypeId { get; set; }

    [Column("user_id")]
    public SiteUserIdentification? UserId { get; set; }

    [Column("update_date")]
    public DateTimeOffset? UpdateDate { get; set; }

    [Column("game_id")]
    public KogdaIgraIdentification? GameId { get; set; }

    [Column("polygon_id")]
    public PolygonIdentification? PolygonId { get; set; }

    [Column("photo_id")]
    public PhotoIdentification? PhotoId { get; set; }

    [Column("updated_user_id")]
    public SiteUserIdentification? UpdatedUserId { get; set; }

    [Column("msg")]
    public string? Msg { get; set; }

    [Column("ip_address")]
    public string? IpAddress { get; set; }

    [Column("review_id")]
    public ReviewIdentification? ReviewId { get; set; }

    [Column("add_uri_id")]
    public GameSuggestionIdentification? AddUriId { get; set; }

    public KiGame? Game { get; set; }
}

/// <summary>
/// Строка <c>ki_years_cache</c> — производный индекс годов. Без ключа; порт его не читает, а только
/// перестраивает, пока может запуститься PHP (вопрос 41).
/// </summary>
[Table("ki_years_cache")]
internal class KiYearsCache
{
    [Column("year")]
    public short? Year { get; set; }

    [Column("region_id")]
    public short? RegionId { get; set; }
}
