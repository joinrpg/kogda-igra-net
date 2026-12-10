using KogdaIgra.Domain.Games;

namespace KogdaIgra.Domain.Tests;

/// <summary>Сборщик тестовой игры с разумными значениями по умолчанию.</summary>
internal static class TestGames
{
    public static readonly DateOnly Today = new(2026, 7, 1);

    public static GameDescription Description { get; } = new(
        new GameName("Тестовая игра"),
        "example.com",
        new GameTypeIdentification(1),
        new SubRegionIdentification(3),
        new PolygonIdentification(900),
        "МГ Тестовая",
        new Email("mg@example.com"),
        120,
        GameSocialLinks.None);

    public static GameEditorialData Editorial { get; } = new(
        GameStatus.Ok,
        GameVisibility.Public,
        HideEmail: false,
        EditorComment: null,
        new AllrpgEventIdentification(12345));

    public static Game Create(GameModeration? moderation = null, GameDate? date = null)
        => new(
            new KogdaIgraIdentification(1),
            Description,
            Editorial,
            GameSchedule.Single(date ?? new GameDate(new DateOnly(2026, 7, 15), 3)),
            moderation ?? GameModeration.Active,
            GameStats.Empty);
}
