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
            [nameof(GameInput.Name), nameof(GameInput.Email), nameof(GameInput.TypeId), nameof(GameInput.SubRegionId), nameof(GameInput.PolygonId)]);
    }
}
