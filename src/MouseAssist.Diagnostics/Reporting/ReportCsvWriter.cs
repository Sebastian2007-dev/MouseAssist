using System.Globalization;

namespace MouseAssist.Diagnostics.Reporting;

/// <summary>
/// Schreibt alle Versuche als CSV (RFC 4180: Komma, Punkt als Dezimaltrenner, eine Zeile je Versuch), geeignet für
/// R, Python oder Tabellenkalkulation. Bedingungen mit Präfix „cond.“, Messwerte ohne Präfix; fehlende Werte leer.
/// </summary>
public static class ReportCsvWriter
{
    public static void WriteTrials(DiagnosticReport report, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(writer);

        var rows = report.Sessions.SelectMany(s => s.Trials.Select(t => (Session: s, Trial: t))).ToArray();
        var conditionKeys = rows.SelectMany(r => r.Trial.Conditions.Keys).Distinct().Order(StringComparer.Ordinal).ToArray();
        var metricKeys = rows.SelectMany(r => r.Trial.Metrics.Keys).Distinct().Order(StringComparer.Ordinal).ToArray();

        string[] fixedColumns = ["testId", "condition", "taskGroup", "seed", "task", "trialIndex", "isPractice", "skipped", "outcome", "isSuccess", "startMs", "durationMs"];
        WriteLine(writer, fixedColumns.Concat(conditionKeys.Select(k => "cond." + k)).Concat(metricKeys));

        foreach (var (session, trial) in rows)
        {
            var origin = session.Trials[0].StartTime;
            var values = new List<string>
            {
                report.Pilot.TestId,
                report.Pilot.Condition,
                session.TaskGroup,
                Format(session.Seed),
                trial.Task,
                Format(trial.TrialIndex),
                Format(trial.IsPractice),
                Format(trial.Skipped),
                trial.Outcome ?? string.Empty,
                trial.IsSuccess is { } success ? Format(success) : string.Empty,
                Format((trial.StartTime - origin).TotalMilliseconds),
                Format(trial.Duration.TotalMilliseconds),
            };
            values.AddRange(conditionKeys.Select(k => trial.Conditions.TryGetValue(k, out var v) ? Format(v) : string.Empty));
            values.AddRange(metricKeys.Select(k => trial.Metrics.TryGetValue(k, out var v) ? Format(v) : string.Empty));
            WriteLine(writer, values);
        }
    }

    private static string Format(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Format(bool value) => value ? "1" : "0";

    private static void WriteLine(TextWriter writer, IEnumerable<string> values)
    {
        writer.Write(string.Join(',', values.Select(Escape)));
        writer.Write("\r\n");
    }

    private static string Escape(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
}
