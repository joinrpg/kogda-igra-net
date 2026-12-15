using System.Collections.Immutable;
using KogdaIgra.Domain.Games;
using KogdaIgra.Services.Validation;

namespace KogdaIgra.Services.Games;

/// <summary>
/// Сырой ввод формы игры — то, что пришло из POST, без веб-типов. Portal биндит форму в свою модель,
/// перекладывает сюда и получает либо доменные значения, либо ошибки по полям.
/// </summary>
/// <remarks>
/// Нормализация повторяет <c>do_game_update</c>: всё обрезается по краям, ссылки на соцсети
/// сводятся к хэндлам, нулевое число игроков — «не указано».
/// </remarks>
public sealed record GameInput
{
    public string? Name { get; init; }

    public string? Site { get; init; }

    public int TypeId { get; init; }

    /// <summary><c>sub_region_id</c> из формы; в домене — <see cref="Region"/>.</summary>
    public int SubRegionId { get; init; }

    public int PolygonId { get; init; }

    public string? MasterGroup { get; init; }

    public string? Email { get; init; }

    public int? PlayersCount { get; init; }

    public string? VkGroup { get; init; }

    public string? TelegramChannel { get; init; }

    public string? TelegramContact { get; init; }

    public string? LiveJournalCommunity { get; init; }

    public string? FacebookGroup { get; init; }

    // Редакторские поля: при добавлении посетителем не читаются.
    public GameStatus Status { get; init; }

    public GameVisibility Visibility { get; init; }

    public bool HideEmail { get; init; }

    public string? EditorComment { get; init; }

    public int? AllrpgEventId { get; init; }

    // Только для новой игры.
    public DateOnly? FirstDayStart { get; init; }

    public int DurationDays { get; init; } = 1;

    public InputResult<GameDescription> ParseDescription()
    {
        var errors = ImmutableArray.CreateBuilder<FieldError>();

        GameName? name = null;
        if (string.IsNullOrWhiteSpace(Name))
        {
            errors.Add(new FieldError(nameof(Name), "Укажите название игры"));
        }
        else if (!GameName.TryParse(Name, null, out name))
        {
            errors.Add(new FieldError(nameof(Name), $"Название игры — не длиннее {GameName.MaxLength} символов"));
        }

        Email? email = null;
        if (!string.IsNullOrWhiteSpace(Email) && !JoinRpg.Common.PrimitiveTypes.Email.TryParse(Email, null, out email))
        {
            errors.Add(new FieldError(nameof(Email), "Это не похоже на адрес почты"));
        }

        if (PlayersCount < 0)
        {
            errors.Add(new FieldError(nameof(PlayersCount), "Число игроков не может быть отрицательным"));
        }

        AddIfNotPositive(errors, TypeId, nameof(TypeId), "Выберите тип игры");
        var region = RegionMapping.ToRegion(SubRegionId);
        if (region is null)
        {
            errors.Add(new FieldError(nameof(SubRegionId), "Выберите регион"));
        }

        AddIfNotPositive(errors, PolygonId, nameof(PolygonId), "Выберите полигон");

        if (errors.Count > 0 || name is null || region is not { } validRegion)
        {
            return new InputResult<GameDescription>.Invalid(errors.ToImmutable());
        }

        return new InputResult<GameDescription>.Valid(new GameDescription(
            name,
            NullIfEmpty(Site),
            new GameTypeIdentification(TypeId),
            validRegion,
            new PolygonIdentification(PolygonId),
            MasterGroup?.Trim() ?? "",
            email,
            PlayersCount is > 0 ? PlayersCount : null,
            GameSocialLinks.FromUserInput(VkGroup, TelegramChannel, TelegramContact, LiveJournalCommunity, FacebookGroup)));
    }

    public GameEditorialData ParseEditorial()
        => new(
            Status,
            Visibility,
            HideEmail,
            NullIfEmpty(EditorComment),
            AllrpgEventId is > 0 and var allrpg ? new AllrpgEventIdentification(allrpg) : null);

    public InputResult<DateRange> ParseFirstDate()
        => FirstDayStart is { } start
            ? new InputResult<DateRange>.Valid(DateRange.FromUserInput(start, DurationDays))
            : new InputResult<DateRange>.Invalid([new FieldError(nameof(FirstDayStart), "Укажите день начала игры")]);

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AddIfNotPositive(ImmutableArray<FieldError>.Builder errors, int value, string field, string message)
    {
        if (value <= 0)
        {
            errors.Add(new FieldError(field, message));
        }
    }
}
