namespace KogdaIgra.Dal.Entities;

/// <summary>
/// Строка <c>ki_review</c>. Автор — либо <c>author_id</c>, либо <c>author_name</c>; тема форума
/// (<c>topic_id</c>) побеждает ссылку (<c>review_uri</c>).
/// </summary>
[Table("ki_review")]
internal class KiReview
{
    [Column("review_id")]
    public ReviewIdentification ReviewId { get; set; } = null!;

    [Column("game_id")]
    public KogdaIgraIdentification? GameId { get; set; }

    [Column("author_name")]
    public string? AuthorName { get; set; }

    [Column("topic_id")]
    public long? TopicId { get; set; }

    [Column("review_uri")]
    public string? ReviewUri { get; set; }

    [Column("show_review_flag")]
    public short? ShowReviewFlag { get; set; }

    [Column("author_id")]
    public SiteUserIdentification? AuthorId { get; set; }

    public User? Author { get; set; }
}

/// <summary>Строка <c>ki_photo</c>. Автор — либо <c>author_id</c>, либо <c>photo_author</c>.</summary>
[Table("ki_photo")]
internal class KiPhoto
{
    [Column("photo_id")]
    public PhotoIdentification PhotoId { get; set; } = null!;

    [Column("game_id")]
    public KogdaIgraIdentification? GameId { get; set; }

    [Column("photo_author")]
    public string? PhotoAuthor { get; set; }

    [Column("photo_uri")]
    public string? PhotoUri { get; set; }

    [Column("author_id")]
    public SiteUserIdentification? AuthorId { get; set; }

    [Column("photo_comment")]
    public string? PhotoComment { get; set; }

    [Column("photo_good_flag")]
    public short? PhotoGoodFlag { get; set; }

    public User? Author { get; set; }
}

/// <summary>Строка <c>ki_add_uri</c> — ссылка на анонс от посетителя.</summary>
[Table("ki_add_uri")]
internal class KiAddUri
{
    [Column("add_uri_id")]
    public GameSuggestionIdentification AddUriId { get; set; } = null!;

    [Column("uri")]
    public string? Uri { get; set; }

    [Column("allrpg_info_id")]
    public AllrpgEventIdentification? AllrpgInfoId { get; set; }

    [Column("resolved")]
    public short? Resolved { get; set; }
}
