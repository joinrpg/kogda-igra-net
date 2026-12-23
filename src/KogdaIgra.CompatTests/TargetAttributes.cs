using System.Reflection;

namespace KogdaIgra.CompatTests;

/// <summary>Пропуск теста, когда цель прогона — порт. Против PHP тест идёт всегда.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public abstract class SkipOnDotNetAttribute(string reason) : SkipAttribute(reason)
{
    public override Task<bool> ShouldSkip(TestRegisteredContext context)
        => Task.FromResult(CurrentTarget.Value == CompatTarget.DotNet);

    /// <summary>
    /// Если помечены и класс, и метод, в отчёт идёт причина с метода: она точнее. Без этого постоянные
    /// расхождения выглядели бы как «ещё не портировано».
    /// </summary>
    protected override string GetSkipReason(TestRegisteredContext context)
        => context.TestDetails.ClassType.GetMethod(context.TestDetails.MethodName)
            ?.GetCustomAttributes<SkipOnDotNetAttribute>().FirstOrDefault()?.Reason ?? Reason;
}

/// <summary>
/// Поведение, которое порт сознательно не воспроизводит (ADR 0003, раздел 7): тест идёт только против PHP.
/// Каждой пометке соответствует строка в docs/divergences.md. Пометка постоянная.
/// </summary>
/// <param name="reason">Что делает порт вместо этого.</param>
/// <param name="issue">Где это решено: issue (<c>joinrpg/kogda-igra#74</c>) или раздел документации.</param>
public sealed class PhpOnlyAttribute(string reason, string issue)
    : SkipOnDotNetAttribute($"Только PHP: {reason} ({issue})");

/// <summary>
/// Раздел ещё не портирован: тест пропускается на .NET, пока не сделан указанный issue. Пометка временная,
/// снимается в том же PR, который переносит раздел.
/// </summary>
/// <remarks>
/// На классе — срез, к которому относится класс; на методе — если этому тесту нужен другой, более поздний срез.
/// Обе пометки действуют вместе, поэтому после снятия классовой тест с пометкой на методе остаётся пропущенным.
/// </remarks>
/// <param name="issue">Номер issue в joinrpg/kogda-igra-net.</param>
public sealed class NotPortedAttribute(int issue)
    : SkipOnDotNetAttribute($"Ещё не портировано: joinrpg/kogda-igra-net#{issue}");
