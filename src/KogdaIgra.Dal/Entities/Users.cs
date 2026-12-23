namespace KogdaIgra.Dal.Entities;

/// <summary>Строка <c>users</c>.</summary>
[Table("users")]
internal class User
{
    [Column("user_id")]
    public SiteUserIdentification UserId { get; set; } = null!;

    [Column("username")]
    public string? Username { get; set; }

    [Column("email")]
    public string? Email { get; set; }

    [Column("lastvisit")]
    public DateTimeOffset? LastVisit { get; set; }

    [Column("create_date")]
    public DateOnly? CreateDate { get; set; }

    /// <summary>Не переносится в домен: в проде всегда 0.</summary>
    [Column("editor_flag")]
    public short? EditorFlag { get; set; }

    public ICollection<UserPriv> Privileges { get; set; } = [];
}

/// <summary>Строка <c>user_privs</c>: <c>pid</c> — значение <c>Privilege</c>.</summary>
[Table("user_privs")]
internal class UserPriv
{
    [Column("uid")]
    public SiteUserIdentification Uid { get; set; } = null!;

    [Column("pid")]
    public long Pid { get; set; }
}
