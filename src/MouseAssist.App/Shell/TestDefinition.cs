using MouseAssist.App.Trials;

namespace MouseAssist.App.Shell;

/// <summary>Ein Test im geführten Ablauf: Texte für Intro und Startseite plus der eigentliche Aufgabenablauf.</summary>
/// <param name="Icon">Glyphe aus Segoe Fluent Icons.</param>
/// <param name="HowTo">Kurze Schritte „So geht's“.</param>
internal sealed record TestDefinition(
    string Key,
    string Title,
    string Icon,
    string Description,
    IReadOnlyList<string> HowTo,
    string Duration,
    ITestRunner Runner);
