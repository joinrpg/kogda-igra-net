using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Validation;

namespace KogdaIgra.Domain.Tests;

public class GameEditingTests
{
    [Test]
    public async Task SavingUnchangedPublishedGameWritesNothing()
    {
        var game = TestGames.Create();

        var (_, events) = game.SaveByEditor(game.Description, game.Editorial);

        await Assert.That(events).IsEmpty();
    }

    // do_game_update: порядок — восстановление/одобрение, статус, описание.
    [Test]
    public async Task SavingPendingGameApprovesItAndLogsInPhpOrder()
    {
        var game = TestGames.Create(GameModeration.Pending);

        var (updated, events) = game.SaveByEditor(
            game.Description with { MasterGroup = "Другая МГ" },
            game.Editorial with { Status = GameStatus.Cancelled });

        await Assert.That(updated.Moderation).IsEqualTo(GameModeration.Active);
        await Assert.That(events.Select(e => e.Type)).IsEquivalentTo(
            [UpdateType.GameApproved, UpdateType.GameStatusChanged, UpdateType.GameDescriptionChanged]);
        await Assert.That(events[1].Message).IsEqualTo("OK -> Отменена");
    }

    // do_game_update: сохранение удалённой игры её восстанавливает.
    [Test]
    public async Task SavingDeletedGameRestoresIt()
    {
        var game = TestGames.Create(GameModeration.Removed);

        var (updated, events) = game.SaveByEditor(game.Description, game.Editorial);

        await Assert.That(updated.Moderation).IsEqualTo(GameModeration.Active);
        await Assert.That(events.Select(e => e.Type)).IsEquivalentTo([UpdateType.GameRestored]);
    }

    // status_cell_creator — с расхождением (joinrpg/kogda-igra#158): PHP пишет «Прошла?» уже в последний день.
    [Test]
    public async Task OkGameIsShownAsProbablyPassedAfterItsLastDay()
    {
        var game = TestGames.Create(date: DateRange.FromDuration(TestGames.Today, 1));

        await Assert.That(game.GetDisplayedStatus(TestGames.Today)).IsEqualTo(new DisplayedStatus.AsIs(GameStatus.Ok));
        await Assert.That(game.GetDisplayedStatus(TestGames.Today.AddDays(1))).IsTypeOf<DisplayedStatus.ProbablyPassed>();
    }

    [Test]
    public async Task VisitorSubmissionGoesToModerationWithDefaults()
    {
        var game = NewGame.ByVisitor(TestGames.Description, DateRange.FromDuration(TestGames.Today, 1));

        await Assert.That(game.RequiresModeration).IsTrue();
        await Assert.That(game.Editorial).IsEqualTo(GameEditorialData.ForVisitorSubmission);
        await Assert.That(game.CreationEvent).IsEqualTo(UpdateType.GameSuggested);
    }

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

    [Test]
    [Arguments("www.example.ru", "http://www.example.ru")]
    [Arguments("https://example.ru", "https://example.ru")]
    [Arguments("/game/1", "/game/1")]
    public async Task SiteLinkGetsSchemeWhenMissing(string site, string expected)
        => await Assert.That((TestGames.Description with { Site = site }).SiteHref).IsEqualTo(expected);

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
