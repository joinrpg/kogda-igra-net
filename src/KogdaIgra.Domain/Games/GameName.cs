namespace KogdaIgra.Domain.Games;

/// <summary>Название игры (<c>ki_games.name</c>). В форме — обязательное, до 100 символов.</summary>
/// <remarks>
/// Конструктор не проверяет длину (так устроен <c>[TypedStringValue]</c>): старые записи из БД
/// читаются как есть, а <see cref="Parse(string, IFormatProvider?)"/> для ввода — проверяет.
/// </remarks>
[TypedStringValue(MaxLength = 100)]
public partial record GameName(string Value);
