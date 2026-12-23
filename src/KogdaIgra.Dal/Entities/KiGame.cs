namespace KogdaIgra.Dal.Entities;

/// <summary>
/// Строка <c>ki_games</c> как есть (ADR 0003, раздел 2): легаси-флаги не переводятся, этим занимаются
/// репозитории. Все колонки, кроме ключа, в схеме допускают <c>NULL</c>.
/// </summary>
[Table("ki_games")]
internal class KiGame
{
    [Column("id")]
    public KogdaIgraIdentification Id { get; set; } = null!;

    [Column("name")]
    public string? Name { get; set; }

    [Column("uri")]
    public string? Uri { get; set; }

    [Column("type")]
    public GameTypeIdentification? Type { get; set; }

    [Column("polygon")]
    public PolygonIdentification? Polygon { get; set; }

    [Column("mg")]
    public string? Mg { get; set; }

    [Column("email")]
    public string? Email { get; set; }

    [Column("show_flags")]
    public long? ShowFlags { get; set; }

    [Column("status")]
    public short? Status { get; set; }

    [Column("comment")]
    public string? Comment { get; set; }

    [Column("sub_region_id")]
    public long? SubRegionId { get; set; }

    /// <summary><c>-1</c> — на модерации, <c>0</c> — опубликована, <c>1</c> — удалена или слита.</summary>
    [Column("deleted_flag")]
    public short? DeletedFlag { get; set; }

    [Column("hide_email")]
    public short? HideEmail { get; set; }

    [Column("players_count")]
    public long? PlayersCount { get; set; }

    [Column("review_count")]
    public long? ReviewCount { get; set; }

    [Column("allrpg_info_id")]
    public AllrpgEventIdentification? AllrpgInfoId { get; set; }

    [Column("photo_count")]
    public long? PhotoCount { get; set; }

    [Column("redirect_id")]
    public KogdaIgraIdentification? RedirectId { get; set; }

    [Column("vk_likes")]
    public long? VkLikes { get; set; }

    [Column("vk_club")]
    public string? VkClub { get; set; }

    [Column("lj_comm")]
    public string? LjComm { get; set; }

    [Column("fb_comm")]
    public string? FbComm { get; set; }

    [Column("telegram_channel")]
    public string? TelegramChannel { get; set; }

    [Column("telegram_contact")]
    public string? TelegramContact { get; set; }

    public ICollection<KiGameDate> Dates { get; set; } = [];

    public ICollection<KiUpdate> Updates { get; set; } = [];
}
