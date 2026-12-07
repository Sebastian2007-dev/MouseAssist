using System.Reflection;
using System.Runtime.Versioning;

namespace MouseAssist.Tests.Architecture;

/// <summary>
/// MouseAssist.Core muss ohne Windows-Abhängigkeit bleiben (SOFTWAREPLAN.md, Abschnitt 4),
/// damit Zustandsautomat und Filter plattformunabhängig per Unit- und Replay-Test prüfbar sind.
/// </summary>
public class CoreIndependenceTests
{
    private static readonly string[] ForbiddenReferencePrefixes =
    [
        "MouseAssist.Windows",
        "MouseAssist.App",
        "MouseAssist.Diagnostics",
        "MouseAssist.Storage",
        "PresentationCore",
        "PresentationFramework",
        "WindowsBase",
        "System.Windows",
        "Microsoft.Win32",
    ];

    private static Assembly LoadCore() =>
        Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "MouseAssist.Core.dll"));

    [Fact]
    public void Core_targets_platform_neutral_framework()
    {
        var framework = LoadCore().GetCustomAttribute<TargetFrameworkAttribute>();

        Assert.NotNull(framework);
        Assert.DoesNotContain("windows", framework.FrameworkName, StringComparison.OrdinalIgnoreCase);
        Assert.Null(LoadCore().GetCustomAttribute<TargetPlatformAttribute>());
    }

    [Fact]
    public void Core_does_not_reference_windows_or_other_project_assemblies()
    {
        var offending = LoadCore()
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name => ForbiddenReferencePrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(offending);
    }
}
