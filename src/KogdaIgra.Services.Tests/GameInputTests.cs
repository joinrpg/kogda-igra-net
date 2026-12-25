using KogdaIgra.Domain.Games;
using KogdaIgra.Services.Games;
using KogdaIgra.Services.Validation;

namespace KogdaIgra.Services.Tests;

public class GameInputTests
{
    // do_game_update: trim, хэндлы соцсетей, 0 игроков — «не указано».
    [Test]
    public async Task InputIsNormalizedLikeDoGameUpdate()
    {
        var input = new GameInput
        {
            Name = "  Дракон  ",
            TypeId = 1,
            SubRegionId = 3,
            PolygonId = 900,
            PlayersCount = 0,
            VkGroup = "https://vk.com/dragon_game",
            TelegramContact = "@dragon_mg",
        };

        var result = input.ParseDescription();

        var valid = await Assert.That(result).IsTypeOf<InputResult<GameDescription>.Valid>();
        var description = valid!.Value;
        await Assert.That(description.Name.Value).IsEqualTo("Дракон");
        await Assert.That(description.PlayersCount).IsNull();
        await Assert.That(description.Social.VkGroup).IsEqualTo("dragon_game");
        await Assert.That(description.Social.TelegramContact).IsEqualTo("dragon_mg");
        await Assert.That(description.Email).IsNull();
    }

    [Test]
    public async Task InvalidInputReportsFieldErrors()
    {
        var result = new GameInput { Email = "не почта" }.ParseDescription();

        var invalid = await Assert.That(result).IsTypeOf<InputResult<GameDescription>.Invalid>();
        await Assert.That(invalid!.Errors.Select(e => e.Field)).IsEquivalentTo(
            [nameof(GameInput.Name), nameof(GameInput.Email), nameof(GameInput.TypeId), nameof(GameInput.SubRegionId)]);
    }

    // do_game_update пишет polygon = 0 как есть: это мета-полигон «Неизвестен».
    [Test]
    public async Task UnknownPolygonIsAccepted()
    {
        var result = new GameInput { Name = "Дракон", TypeId = 1, SubRegionId = 3, PolygonId = 0 }.ParseDescription();

        var valid = await Assert.That(result).IsTypeOf<InputResult<GameDescription>.Valid>();
        await Assert.That(valid!.Value.PolygonId).IsEqualTo(new PolygonIdentification(0));
    }

    [Test]
    public async Task ForgedEditorialValuesReportFieldErrors()
    {
        var result = new GameInput { Status = (GameStatus)42, Visibility = (GameVisibility)7 }.ParseEditorial();

        var invalid = await Assert.That(result).IsTypeOf<InputResult<GameEditorialData>.Invalid>();
        await Assert.That(invalid!.Errors.Select(e => e.Field)).IsEquivalentTo(
            [nameof(GameInput.Status), nameof(GameInput.Visibility)]);
    }

    // Вопрос 34: PHP сайт не проверяет, порт проверяет ввод (старые данные — нет).
    [Test]
    [Arguments("www.example.ru", true)]
    [Arguments("https://example.ru/game?id=1", true)]
    [Arguments("игра.рф", true)]
    [Arguments("не сайт", false)]
    [Arguments("javascript:alert(1)", false)]
    [Arguments("mailto:mg@example.ru", false)]
    [Arguments("ftp://example.ru", false)]
    [Arguments("localhost", false)]
    public async Task SiteInputIsValidatedAsWebAddress(string site, bool valid)
    {
        var result = new GameInput { Name = "Дракон", TypeId = 1, SubRegionId = 3, Site = site }.ParseDescription();

        await Assert.That(result is InputResult<GameDescription>.Valid).IsEqualTo(valid);
    }

    [Test]
    public async Task UnchangedLegacySiteDoesNotBlockSaving()
    {
        var input = new GameInput { Name = "Дракон", TypeId = 1, SubRegionId = 3, Site = "mailto:mg@example.ru" };

        await Assert.That(input.ParseDescription(savedSite: "mailto:mg@example.ru")).IsTypeOf<InputResult<GameDescription>.Valid>();
        await Assert.That(input.ParseDescription(savedSite: "https://example.ru")).IsTypeOf<InputResult<GameDescription>.Invalid>();
    }
}
