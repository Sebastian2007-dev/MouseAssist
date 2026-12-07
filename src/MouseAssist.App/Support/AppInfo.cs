using System.Reflection;

namespace MouseAssist.App.Support;

/// <summary>Version und hinterlegter Empfänger des Builds (V01).</summary>
internal static class AppInfo
{
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unbekannt";

    /// <summary>Empfänger für Rückmeldungen; null im Entwickler-Build (dann nur Datei speichern).</summary>
    public static string? SupportAddress { get; } =
        Storage.Support.SupportAddress.Decode(typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "SupportToken")?.Value);
}
