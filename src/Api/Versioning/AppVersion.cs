using System.Reflection;

namespace Api.Versioning;

/// <summary>
/// Version assigned by the build (ADR 19), read from <see cref="AssemblyInformationalVersionAttribute"/>:
/// <c>0.2.0+e4f5a6b</c> for releases, <c>0.2.0-dev.15+a1b2c3d</c> for pre-releases.
/// </summary>
public static class AppVersion
{
    /// <summary>Reported when the assembly carries no informational version.</summary>
    public const string Unknown = "unknown";

    /// <summary>Version of the running API.</summary>
    public static string Current { get; } = From(typeof(AppVersion).Assembly);

    /// <summary>Informational version of <paramref name="assembly"/>, or <see cref="Unknown"/>.</summary>
    public static string From(Assembly assembly)
    {
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return string.IsNullOrWhiteSpace(version) ? Unknown : version;
    }
}
