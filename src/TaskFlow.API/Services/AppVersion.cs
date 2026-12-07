using System.Reflection;

namespace TaskFlow.API.Services;

/// <summary>
/// Identificação da build em execução. O SHA do commit é gravado no assembly durante a
/// compilação (SourceRevisionId), portanto corresponde à imagem realmente executada.
/// </summary>
public sealed record AppVersion(string Application, string Version, string Commit)
{
    public static AppVersion Current { get; } = FromAssembly(typeof(AppVersion).Assembly);

    public static AppVersion FromAssembly(Assembly assembly)
    {
        // Formato: "1.0.0+<sha do commit>" quando SourceRevisionId está disponível.
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "0.0.0";
        var parts = informational.Split('+', 2);
        var commit = parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : "unknown";
        return new AppVersion("TaskFlow", parts[0], commit);
    }
}
