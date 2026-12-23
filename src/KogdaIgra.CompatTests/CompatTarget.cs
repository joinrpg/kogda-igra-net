namespace KogdaIgra.CompatTests;

/// <summary>Против чего идёт прогон.</summary>
public enum CompatTarget
{
    /// <summary>PHP-оригинал — оракул, цель по умолчанию.</summary>
    Php,

    /// <summary>Порт, <c>KogdaIgra.Portal</c>.</summary>
    DotNet,
}

/// <summary>Выбор цели прогона.</summary>
public static class CurrentTarget
{
    /// <summary>Переменная окружения с целью: <c>php</c> (по умолчанию) или <c>dotnet</c>.</summary>
    public const string EnvironmentVariable = "COMPAT_TARGET";

    /// <summary>
    /// Цель текущего прогона. Незнакомое значение — ошибка: с молчаливым откатом на PHP
    /// опечатка в CI выглядела бы как зелёный прогон порта.
    /// </summary>
    public static CompatTarget Value => Environment.GetEnvironmentVariable(EnvironmentVariable) switch
    {
        null or "" or "php" => CompatTarget.Php,
        "dotnet" => CompatTarget.DotNet,
        var unknown => throw new InvalidOperationException(
            $"Неизвестная цель {EnvironmentVariable}={unknown}: ожидается php или dotnet."),
    };
}
