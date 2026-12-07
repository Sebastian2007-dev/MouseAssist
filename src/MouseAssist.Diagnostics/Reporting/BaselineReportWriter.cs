using System.Globalization;

namespace MouseAssist.Diagnostics.Reporting;

/// <summary>
/// Erzeugt den Baseline-Bericht als Markdown nach der Berichtsvorlage in TESTKONZEPT.md (Abschnitt 6).
/// Freitextfelder für Beobachtungen und Entscheidung bleiben zum Ausfüllen offen. Keine Diagnosen, keine Signifikanzaussagen.
/// </summary>
public static class BaselineReportWriter
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static void Write(DiagnosticReport report, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(writer);

        var p = report.Pilot;
        var e = report.Environment;
        var t = e.Thresholds;

        writer.WriteLine($"# Baseline-Bericht {Text(p.TestId)}");
        writer.WriteLine();
        writer.WriteLine($"Test-ID: {Text(p.TestId)} · Bedingung: {Text(p.Condition)} · Erstellt: {report.CreatedAt.ToString("yyyy-MM-dd HH:mm", German)} · App: {report.AppVersion}");
        writer.WriteLine();
        writer.WriteLine("## Kontext");
        writer.WriteLine();
        writer.WriteLine($"- Gerät: {Text(p.MouseDevice)}");
        writer.WriteLine($"- Bildschirm/DPI (Angabe): {Text(p.DisplaySetup)}; gemessen: Skalierung {Num(e.DpiScale * 100, "0")} %, {e.MonitorCount} Monitor(e), virtueller Bildschirm {e.VirtualScreen.Width}×{e.VirtualScreen.Height} px");
        writer.WriteLine($"- Windows: {e.OsVersion}");
        writer.WriteLine($"- Doppelklickzeit {Num(t.DoubleClickTime.TotalMilliseconds, "0")} ms, Doppelklick-Bereich {t.DoubleClickWidth}×{t.DoubleClickHeight} px, Drag ab {t.DragWidth}×{t.DragHeight} px");
        writer.WriteLine($"- Zeigergeschwindigkeit: {Opt(e.PointerSpeed)} · Zeigerbeschleunigung: {YesNo(e.EnhancePointerPrecision)} · Tasten vertauscht: {YesNo(e.ButtonsSwapped)}");
        writer.WriteLine($"- Dominante Hand (freiwillig): {Text(p.DominantHand)}");
        writer.WriteLine($"- Subjektive Schwierigkeiten: {Text(p.ReportedDifficulties)}");
        writer.WriteLine($"- Anstrengung (1–5): {Opt(p.Effort)} · Zufriedenheit (1–5): {Opt(p.Satisfaction)}");
        writer.WriteLine();

        writer.WriteLine("## Sitzungen");
        writer.WriteLine();
        writer.WriteLine("| Aufgabengruppe | Status | Bearbeitet / geplant | Plan-Seed |");
        writer.WriteLine("|---|---|---:|---:|");
        foreach (var s in report.Sessions)
        {
            writer.WriteLine($"| {s.TaskGroup} | {s.State} | {s.Trials.Count} / {s.PlannedTrials} | {s.Seed} |");
        }

        writer.WriteLine();
        writer.WriteLine("## Ergebnisse je Aufgabe");
        writer.WriteLine();
        writer.WriteLine("Gültige Versuche ohne Übung; Abbrüche separat. Bei wenigen Versuchen sind P90/P95 nur grobe Hinweise.");
        writer.WriteLine();
        writer.WriteLine("| Aufgabe | Versuche | Fehler | Fehlerquote | Abbrüche | Medianzeit erfolgreich (ms) | Häufigste Fehler |");
        writer.WriteLine("|---|---:|---:|---:|---:|---:|---|");
        foreach (var s in report.Statistics)
        {
            var errors = s.ErrorCounts.Count == 0 ? "–" : string.Join(", ", s.ErrorCounts.Select(c => $"{c.Key} ({c.Value})"));
            writer.WriteLine(
                $"| {TaskKeys.DisplayName(s.Task)} | {s.ValidTrials} | {s.Errors} | {(s.ErrorRate is { } r ? Num(r * 100, "0.#") + " %" : "–")} | {s.SkippedTrials} | {(s.SuccessDurationMs is { } d ? Num(d.Median, "0") : "–")} | {errors} |");
        }

        writer.WriteLine();
        writer.WriteLine("## Messwerte");
        writer.WriteLine();
        writer.WriteLine("| Aufgabe | Messwert | n | Median | P90 | P95 | Max |");
        writer.WriteLine("|---|---|---:|---:|---:|---:|---:|");
        foreach (var s in report.Statistics)
        {
            foreach (var (metric, d) in s.Metrics)
            {
                writer.WriteLine($"| {TaskKeys.DisplayName(s.Task)} | {MetricKeys.DisplayName(metric)} | {d.Count} | {Value(d.Median)} | {Value(d.P90)} | {Value(d.P95)} | {Value(d.Max)} |");
            }
        }

        writer.WriteLine();
        writer.WriteLine("## Beobachtungen und Entscheidung");
        writer.WriteLine();
        writer.WriteLine($"Anmerkungen: {Text(p.Notes)}  ");
        writer.WriteLine("Unerwartete Probleme: ___  ");
        writer.WriteLine("Nutzerfeedback: ___  ");
        writer.WriteLine("Neue oder bestätigte Probleme (PROBLEMKATALOG.md): ___  ");
        writer.WriteLine("Entscheidung (behalten/anpassen/verwerfen): ___  ");
        writer.WriteLine("Begründung: ___");
    }

    private static string Text(string value) => string.IsNullOrWhiteSpace(value) ? "___" : value.Replace("|", "/", StringComparison.Ordinal).ReplaceLineEndings(" ");

    private static string Opt(int? value) => value?.ToString(German) ?? "–";

    private static string YesNo(bool? value) => value switch { true => "ja", false => "nein", null => "–" };

    private static string Num(double value, string format) => value.ToString(format, German);

    private static string Value(double value) => Num(value, Math.Abs(value) >= 100 ? "0" : "0.#");
}
