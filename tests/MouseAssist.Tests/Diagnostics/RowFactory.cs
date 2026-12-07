using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Reporting;

namespace MouseAssist.Tests.Diagnostics;

/// <summary>Knappe Versuchszeilen für Noten- und Empfehlungstests.</summary>
internal static class RowFactory
{
    private static int _index;

    public static TrialResultRow Row(string task, string outcome, params (string Key, double Value)[] metrics) => new(
        task,
        _index++,
        IsPractice: false,
        Skipped: false,
        outcome,
        outcome is "Success" or "Hit",
        new MonotonicTimestamp(0),
        new MonotonicTimestamp(TimeSpan.TicksPerSecond),
        new Dictionary<string, double>(),
        metrics.ToDictionary(m => m.Key, m => m.Value),
        []);

    public static IEnumerable<TrialResultRow> Many(int count, string task, string outcome, params (string Key, double Value)[] metrics) =>
        Enumerable.Range(0, count).Select(_ => Row(task, outcome, metrics));
}
