using System.Collections.Immutable;

namespace KogdaIgra.Services.Validation;

/// <summary>Ошибка ввода, привязанная к полю формы.</summary>
/// <param name="Field">Имя свойства входной модели (<c>nameof(...)</c>) — по нему UI ставит ошибку к полю.</param>
/// <param name="Message">Текст для пользователя, по-русски.</param>
public sealed record FieldError(string Field, string Message);

/// <summary>
/// Результат разбора пользовательского ввода в доменный тип. Домен не знает про формы, но отдаёт
/// ошибки в виде, который форма может показать без перевода.
/// </summary>
public closed record InputResult<T>
{
    public sealed record Valid(T Value) : InputResult<T>;

    public sealed record Invalid(ImmutableArray<FieldError> Errors) : InputResult<T>;

    public bool IsValid => this is Valid;
}
