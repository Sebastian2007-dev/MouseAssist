using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Explorer;

public enum ExplorerTaskKind
{
    /// <summary>Datei per Doppelklick öffnen.</summary>
    Open,

    /// <summary>Datei per Ziehen in einen Ordner verschieben.</summary>
    Move,

    /// <summary>Umbenennen per langsamem zweitem Klick beginnen (ohne Texteingabe).</summary>
    Rename,
}

/// <param name="Items">Einträge in Anzeigereihenfolge.</param>
/// <param name="InitiallySelectedId">Zu Beginn markierter Eintrag; beim Öffnen einer bereits markierten Datei entsteht leicht ein Umbenennen.</param>
public sealed record ExplorerTrialSpec(
    int Index,
    bool IsPractice,
    ExplorerTaskKind Kind,
    string TargetId,
    string? DestinationId,
    string? InitiallySelectedId,
    IReadOnlyList<ExplorerItem> Items) : ITrialSpec
{
    public ExplorerItem Target => Items.First(i => i.Id == TargetId);

    public ExplorerItem? Destination => DestinationId is null ? null : Items.First(i => i.Id == DestinationId);

    public bool IsFolder(string id) => Items.Any(i => i.Id == id && i.IsFolder);
}

public enum ExplorerTrialOutcome
{
    Success,

    /// <summary>Keine verändernde Aktion.</summary>
    NoAction,

    /// <summary>Gewünschte Aktion an falschem Eintrag oder in falschen Ordner.</summary>
    WrongItem,

    UnintendedOpen,

    UnintendedRename,

    UnintendedMove,
}

/// <param name="UnintendedActionCount">Verändernde Aktionen, die nicht der erwarteten Aktion entsprechen.</param>
public sealed record ExplorerTrialEvaluation(
    ExplorerTrialOutcome Outcome,
    bool ExpectedActionPerformed,
    int UnintendedActionCount,
    IReadOnlyList<ExplorerAction> Actions);

/// <summary>
/// Erwartete Aktion je Aufgabe: Öffnen = Open(Ziel); Verschieben = Moved(Ziel → Zielordner); Umbenennen = RenameStarted(Ziel).
/// Jede andere verändernde Aktion (Öffnen, Umbenennen, Verschieben) ist unbeabsichtigt; Markieren, Kontextmenü und
/// abgebrochenes Ziehen sind harmlos. Die erste unbeabsichtigte Aktion bestimmt das Ergebnis, auch wenn die erwartete
/// Aktion später noch gelang.
/// </summary>
public static class ExplorerTrialEvaluator
{
    public static ExplorerTrialEvaluation Evaluate(ExplorerTrialSpec spec, IReadOnlyList<ExplorerAction> actions)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(actions);

        var changing = actions.Where(a => a.ChangesState).ToArray();
        var expected = changing.Where(a => IsExpected(spec, a)).ToArray();
        var unintended = changing.Where(a => !IsExpected(spec, a)).ToArray();

        var outcome = unintended.FirstOrDefault() switch
        {
            { } first when first.Kind == ExpectedKind(spec.Kind) => ExplorerTrialOutcome.WrongItem,
            { Kind: ExplorerActionKind.Moved } => ExplorerTrialOutcome.UnintendedMove,
            { Kind: ExplorerActionKind.RenameStarted } => ExplorerTrialOutcome.UnintendedRename,
            { Kind: ExplorerActionKind.Open } => ExplorerTrialOutcome.UnintendedOpen,
            _ => expected.Length > 0 ? ExplorerTrialOutcome.Success : ExplorerTrialOutcome.NoAction,
        };

        return new ExplorerTrialEvaluation(outcome, expected.Length > 0, unintended.Length, actions);
    }

    public static ExplorerActionKind ExpectedKind(ExplorerTaskKind kind) => kind switch
    {
        ExplorerTaskKind.Open => ExplorerActionKind.Open,
        ExplorerTaskKind.Move => ExplorerActionKind.Moved,
        ExplorerTaskKind.Rename => ExplorerActionKind.RenameStarted,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static bool IsExpected(ExplorerTrialSpec spec, ExplorerAction action) =>
        action.Kind == ExpectedKind(spec.Kind)
        && action.ItemId == spec.TargetId
        && (spec.Kind != ExplorerTaskKind.Move || action.DestinationId == spec.DestinationId);
}

public sealed class ExplorerTrialProtocol : ITrialProtocol<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation>
{
    public ExplorerTrialProtocol(GestureThresholds thresholds, TimeSpan settleTime)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        Thresholds = thresholds;
        SettleTime = settleTime > thresholds.DoubleClickTime ? settleTime : thresholds.DoubleClickTime;
    }

    public GestureThresholds Thresholds { get; }

    public TimeSpan SettleTime { get; }

    public IReadOnlyList<ExplorerAction> Simulate(ExplorerTrialSpec spec, ExplorerLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return ExplorerSimulator.Run(events, layout, spec.IsFolder, Thresholds, now, spec.InitiallySelectedId);
    }

    /// <summary>
    /// Abgeschlossen, sobald eine verändernde Aktion stattfand, keine Taste gedrückt ist und seit dem letzten Up bzw.
    /// der Aktion die Wartezeit vergangen ist. Nur Markieren schließt den Versuch nicht ab.
    /// </summary>
    public bool IsComplete(ExplorerTrialSpec spec, ExplorerLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        var changing = Simulate(spec, layout, events, now).Where(a => a.ChangesState).ToArray();
        if (changing.Length == 0)
        {
            return false;
        }

        var presses = ButtonPressExtractor.Extract(events, Thresholds);
        if (presses.Any(p => !p.IsReleased))
        {
            return false;
        }

        var lastActivity = presses.Select(p => p.UpTime!.Value).Append(changing.Max(a => a.Time)).Max();
        return now - lastActivity >= SettleTime;
    }

    public ExplorerTrialEvaluation Evaluate(ExplorerTrialSpec spec, ExplorerLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now) =>
        ExplorerTrialEvaluator.Evaluate(spec, Simulate(spec, layout, events, now));
}

/// <summary>Umfang der Explorer-Simulation; TESTKONZEPT.md: 15 Wiederholungen, hier je 5 pro Aufgabe.</summary>
public sealed record ExplorerBatteryOptions
{
    public int TrialsPerKind { get; init; } = 5;

    /// <summary>Ein Übungsversuch je Aufgabe.</summary>
    public int PracticeTrialsPerKind { get; init; } = 1;

    /// <summary>Anteil der Öffnen-Aufgaben, bei denen die Datei schon markiert ist.</summary>
    public double OpenPreselectedShare { get; init; } = 0.5;
}

public static class ExplorerBatteryPlanner
{
    /// <summary>Feste Dummy-Einträge mit alltagsnahen, fiktiven Namen; keine echten Dateien.</summary>
    public static IReadOnlyList<ExplorerItem> DummyItems { get; } =
    [
        new("f-fotos", "Fotos", IsFolder: true),
        new("f-briefe", "Briefe", IsFolder: true),
        new("f-rezepte", "Rezepte", IsFolder: true),
        new("d-urlaub", "Urlaub am See.jpg", IsFolder: false),
        new("d-einkauf", "Einkaufsliste.txt", IsFolder: false),
        new("d-brief", "Brief an die Familie.docx", IsFolder: false),
        new("d-geburtstag", "Geburtstagsfeier.jpg", IsFolder: false),
        new("d-rechnung", "Rechnung Heizung.pdf", IsFolder: false),
        new("d-kuchen", "Apfelkuchen.txt", IsFolder: false),
    ];

    /// <summary>Übung zuerst (eine je Aufgabe), danach alle Aufgaben gemischt; Reihenfolge der Einträge je Versuch neu gemischt.</summary>
    public static IReadOnlyList<ExplorerTrialSpec> Create(ExplorerBatteryOptions options, int seed)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.TrialsPerKind < 0 || options.PracticeTrialsPerKind < 0 || options.OpenPreselectedShare is < 0 or > 1)
        {
            throw new ArgumentException("Ungültige Explorer-Optionen.", nameof(options));
        }

#pragma warning disable CA5394 // Nur reproduzierbare Versuchsreihenfolge, nicht sicherheitsrelevant.
        var random = new Random(seed);
        var kinds = Enum.GetValues<ExplorerTaskKind>();
        var practice = kinds.SelectMany(k => Enumerable.Repeat(k, options.PracticeTrialsPerKind)).ToArray();
        var real = kinds.SelectMany(k => Enumerable.Repeat(k, options.TrialsPerKind)).ToArray();
        random.Shuffle(real);

        var files = DummyItems.Where(i => !i.IsFolder).ToArray();
        var folders = DummyItems.Where(i => i.IsFolder).ToArray();
        var plan = new List<ExplorerTrialSpec>();

        foreach (var (kind, isPractice) in practice.Select(k => (k, true)).Concat(real.Select(k => (k, false))))
        {
            var items = DummyItems.ToArray();
            random.Shuffle(items);
            var target = files[random.Next(files.Length)];
            var destination = kind == ExplorerTaskKind.Move ? folders[random.Next(folders.Length)].Id : null;
            var preselected = kind == ExplorerTaskKind.Open && random.NextDouble() < options.OpenPreselectedShare ? target.Id : null;
            plan.Add(new ExplorerTrialSpec(plan.Count, isPractice, kind, target.Id, destination, preselected, items));
        }
#pragma warning restore CA5394

        return plan;
    }
}

public static class ExplorerBatterySummary
{
    public static IReadOnlyList<TaskSummary<ExplorerTaskKind, ExplorerTrialOutcome>> Create(
        IEnumerable<TrialRecord<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation>> results) =>
        TaskSummary.Create(results, s => s.Kind, e => e.Outcome, ExplorerTrialOutcome.Success);
}
