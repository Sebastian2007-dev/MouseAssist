using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.Diagnostics.Clicks;

/// <summary>Vorgabe für einen Versuch in Layout-Einheiten der Oberfläche (WPF: geräteunabhängige Pixel).</summary>
/// <param name="AngleDegrees">Richtung vom Flächenmittelpunkt zum Ziel.</param>
public sealed record ClickTrialSpec(
    int Index,
    ClickTaskKind Kind,
    bool IsPractice,
    double TargetSize,
    double Distance,
    double AngleDegrees) : ITrialSpec;

/// <summary>
/// Umfang der Klickaufgaben. Standardwerte sind die vorgeschlagenen Startwerte aus TESTKONZEPT.md (Abschnitt 2),
/// Zielgrößen und Abstände eigene Annahmen; alles zu validieren.
/// </summary>
public sealed record ClickBatteryOptions
{
    public IReadOnlyList<double> SingleClickTargetSizes { get; init; } = [24, 48, 96];

    public IReadOnlyList<double> SingleClickDistances { get; init; } = [150, 300];

    public int SingleClickTrials { get; init; } = 30;

    public int DoubleClickTrials { get; init; } = 20;

    public int SeparateClickTrials { get; init; } = 15;

    /// <summary>Übungsversuche je Aufgabe; fließen nicht in die Auswertung ein.</summary>
    public int PracticeTrialsPerTask { get; init; } = 3;

    /// <summary>Größe des Ordnerziels bzw. des Ziels für getrennte Klicks.</summary>
    public double FolderTargetSize { get; init; } = 64;

    /// <summary>Maximaler Abstand vom Mittelpunkt für Doppelklick- und Getrennt-Ziele (zufällig zwischen 0 und diesem Wert).</summary>
    public double FolderMaxDistance { get; init; } = 250;
}

/// <summary>
/// Erzeugt den Versuchsplan: Blöcke je Aufgabe (Einzelklick, Doppelklick, getrennte Klicks), jeweils Übung zuerst,
/// danach randomisierte Reihenfolge. Gleicher Seed ergibt denselben Plan (reproduzierbar).
/// </summary>
public static class ClickBatteryPlanner
{
    public static IReadOnlyList<ClickTrialSpec> Create(ClickBatteryOptions options, int seed)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);

        // Nicht sicherheitsrelevant: nur für reproduzierbare Versuchsreihenfolge.
#pragma warning disable CA5394
        var random = new Random(seed);
        var plan = new List<ClickTrialSpec>();

        var combos = options.SingleClickTargetSizes
            .SelectMany(size => options.SingleClickDistances.Select(distance => (size, distance)))
            .ToArray();

        AddBlock(ClickTaskKind.SingleClick, options.SingleClickTrials, i => combos[i % combos.Length]);
        AddBlock(ClickTaskKind.DoubleClick, options.DoubleClickTrials, _ => (options.FolderTargetSize, random.NextDouble() * options.FolderMaxDistance));
        AddBlock(ClickTaskKind.SeparateClicks, options.SeparateClickTrials, _ => (options.FolderTargetSize, random.NextDouble() * options.FolderMaxDistance));

        return plan;

        void AddBlock(ClickTaskKind kind, int trials, Func<int, (double Size, double Distance)> layout)
        {
            var practice = Enumerable.Range(0, options.PracticeTrialsPerTask).Select(_ => layout(random.Next(combos.Length))).ToArray();
            var real = Enumerable.Range(0, trials).Select(layout).ToArray();
            random.Shuffle(real);

            foreach (var (item, isPractice) in practice.Select(p => (p, true)).Concat(real.Select(r => (r, false))))
            {
                plan.Add(new ClickTrialSpec(plan.Count, kind, isPractice, item.Size, item.Distance, random.NextDouble() * 360));
            }
        }
#pragma warning restore CA5394
    }

    private static void Validate(ClickBatteryOptions options)
    {
        if (options.SingleClickTargetSizes.Count == 0 || options.SingleClickDistances.Count == 0)
        {
            throw new ArgumentException("Mindestens eine Zielgröße und ein Abstand erforderlich.", nameof(options));
        }

        if (options.SingleClickTargetSizes.Any(s => s <= 0) || options.FolderTargetSize <= 0)
        {
            throw new ArgumentException("Zielgrößen müssen positiv sein.", nameof(options));
        }

        if (options.SingleClickDistances.Any(d => d < 0) || options.FolderMaxDistance < 0)
        {
            throw new ArgumentException("Abstände dürfen nicht negativ sein.", nameof(options));
        }

        if (options.SingleClickTrials < 0 || options.DoubleClickTrials < 0 || options.SeparateClickTrials < 0 || options.PracticeTrialsPerTask < 0)
        {
            throw new ArgumentException("Versuchsanzahlen dürfen nicht negativ sein.", nameof(options));
        }
    }
}
