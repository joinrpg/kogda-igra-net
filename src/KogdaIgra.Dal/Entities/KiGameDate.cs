namespace KogdaIgra.Dal.Entities;

/// <summary>
/// Строка <c>ki_game_date</c>: одна дата игры. <c>order = 0</c> — текущая, дальше — прежние.
/// <c>time</c> — длительность в днях, однодневная игра — 1 (в старых данных бывает 0, читается как 1).
/// </summary>
[Table("ki_game_date")]
internal class KiGameDate
{
    [Column("game_date_id")]
    public long GameDateId { get; set; }

    [Column("game_id")]
    public KogdaIgraIdentification? GameId { get; set; }

    [Column("begin")]
    public DateOnly? Begin { get; set; }

    [Column("time")]
    public short? Time { get; set; }

    /// <summary>Не переносится в домен: в проде всегда 0.</summary>
    [Column("hidden_flag")]
    public short? HiddenFlag { get; set; }

    [Column("order")]
    public long? Order { get; set; }

    public KiGame? Game { get; set; }
}
