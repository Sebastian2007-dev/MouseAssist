using System.Text.Encodings.Web;
using System.Text.Json;
using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.Reporting;

/// <summary>
/// Schreibt den Bericht als JSON (Schema <see cref="DiagnosticReport.SchemaVersion"/>). Zeiten der Versuche in ms relativ
/// zum ersten Versuch der jeweiligen Sitzung, Ereigniszeiten relativ zum Versuchsbeginn. Rohereignisse nur auf Wunsch.
/// </summary>
public static class ReportJsonWriter
{
    public static void Write(DiagnosticReport report, Stream stream, bool includeRawEvents)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(stream);

        using var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        w.WriteStartObject();
        w.WriteNumber("schemaVersion", DiagnosticReport.SchemaVersion);
        w.WriteString("createdAt", report.CreatedAt);
        w.WriteString("appVersion", report.AppVersion);
        w.WriteBoolean("includesRawEvents", includeRawEvents);

        WritePilot(w, report.Pilot);
        WriteEnvironment(w, report.Environment);

        w.WriteStartArray("statistics");
        foreach (var s in report.Statistics)
        {
            WriteStatistics(w, s);
        }

        w.WriteEndArray();

        w.WriteStartArray("sessions");
        foreach (var session in report.Sessions)
        {
            WriteSession(w, session, includeRawEvents);
        }

        w.WriteEndArray();
        w.WriteEndObject();
    }

    private static void WritePilot(Utf8JsonWriter w, PilotInfo p)
    {
        w.WriteStartObject("pilot");
        w.WriteString("testId", p.TestId);
        w.WriteString("condition", p.Condition);
        w.WriteString("mouseDevice", p.MouseDevice);
        w.WriteString("displaySetup", p.DisplaySetup);
        w.WriteString("dominantHand", p.DominantHand);
        w.WriteString("reportedDifficulties", p.ReportedDifficulties);
        WriteNullable(w, "effort", p.Effort);
        WriteNullable(w, "satisfaction", p.Satisfaction);
        w.WriteString("notes", p.Notes);
        w.WriteEndObject();
    }

    private static void WriteEnvironment(Utf8JsonWriter w, ReportEnvironment e)
    {
        w.WriteStartObject("environment");
        w.WriteString("osVersion", e.OsVersion);
        w.WriteNumber("doubleClickTimeMs", e.Thresholds.DoubleClickTime.TotalMilliseconds);
        w.WriteNumber("doubleClickWidthPx", e.Thresholds.DoubleClickWidth);
        w.WriteNumber("doubleClickHeightPx", e.Thresholds.DoubleClickHeight);
        w.WriteNumber("dragWidthPx", e.Thresholds.DragWidth);
        w.WriteNumber("dragHeightPx", e.Thresholds.DragHeight);
        w.WriteNumber("dpiScale", e.DpiScale);
        w.WriteNumber("monitorCount", e.MonitorCount);
        w.WriteStartObject("virtualScreenPx");
        w.WriteNumber("left", e.VirtualScreen.Left);
        w.WriteNumber("top", e.VirtualScreen.Top);
        w.WriteNumber("width", e.VirtualScreen.Width);
        w.WriteNumber("height", e.VirtualScreen.Height);
        w.WriteEndObject();
        WriteNullable(w, "pointerSpeed", e.PointerSpeed);
        WriteNullable(w, "enhancePointerPrecision", e.EnhancePointerPrecision);
        WriteNullable(w, "buttonsSwapped", e.ButtonsSwapped);
        w.WriteEndObject();
    }

    private static void WriteStatistics(Utf8JsonWriter w, TaskStatistics s)
    {
        w.WriteStartObject();
        w.WriteString("task", s.Task);
        w.WriteNumber("validTrials", s.ValidTrials);
        w.WriteNumber("skippedTrials", s.SkippedTrials);
        w.WriteNumber("practiceTrials", s.PracticeTrials);
        w.WriteNumber("successes", s.Successes);
        WriteNullable(w, "errorRate", s.ErrorRate);
        w.WriteStartObject("errorCounts");
        foreach (var (outcome, count) in s.ErrorCounts)
        {
            w.WriteNumber(outcome, count);
        }

        w.WriteEndObject();
        w.WriteStartObject("metrics");
        foreach (var (metric, distribution) in s.Metrics)
        {
            WriteDistribution(w, metric, distribution);
        }

        w.WriteEndObject();
        if (s.SuccessDurationMs is { } d)
        {
            WriteDistribution(w, "successDurationMs", d);
        }

        w.WriteEndObject();
    }

    private static void WriteDistribution(Utf8JsonWriter w, string name, Distribution d)
    {
        w.WriteStartObject(name);
        w.WriteNumber("count", d.Count);
        w.WriteNumber("min", Round(d.Min));
        w.WriteNumber("median", Round(d.Median));
        w.WriteNumber("mean", Round(d.Mean));
        w.WriteNumber("p90", Round(d.P90));
        w.WriteNumber("p95", Round(d.P95));
        w.WriteNumber("max", Round(d.Max));
        w.WriteEndObject();
    }

    private static void WriteSession(Utf8JsonWriter w, SessionReport session, bool includeRawEvents)
    {
        w.WriteStartObject();
        w.WriteString("taskGroup", session.TaskGroup);
        w.WriteNumber("seed", session.Seed);
        w.WriteString("state", session.State);
        w.WriteNumber("plannedTrials", session.PlannedTrials);

        var origin = session.Trials.Count == 0 ? default : session.Trials[0].StartTime;
        w.WriteStartArray("trials");
        foreach (var t in session.Trials)
        {
            w.WriteStartObject();
            w.WriteString("task", t.Task);
            w.WriteNumber("trialIndex", t.TrialIndex);
            w.WriteBoolean("isPractice", t.IsPractice);
            w.WriteBoolean("skipped", t.Skipped);
            if (t.Outcome is null)
            {
                w.WriteNull("outcome");
            }
            else
            {
                w.WriteString("outcome", t.Outcome);
            }

            WriteNullable(w, "isSuccess", t.IsSuccess);
            w.WriteNumber("startMs", Round((t.StartTime - origin).TotalMilliseconds));
            w.WriteNumber("durationMs", Round(t.Duration.TotalMilliseconds));
            WriteNumbers(w, "conditions", t.Conditions);
            WriteNumbers(w, "metrics", t.Metrics);

            if (includeRawEvents)
            {
                w.WriteStartArray("events");
                foreach (var e in t.Events)
                {
                    WriteEvent(w, e, t);
                }

                w.WriteEndArray();
            }

            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteEndObject();
    }

    private static void WriteEvent(Utf8JsonWriter w, InputEvent e, TrialResultRow trial)
    {
        w.WriteStartObject();
        w.WriteNumber("tMs", Round((e.Timestamp - trial.StartTime).TotalMilliseconds));
        w.WriteString("kind", e.Kind.ToString());
        w.WriteNumber("x", e.Position.X);
        w.WriteNumber("y", e.Position.Y);
        if (e.Kind is InputEventKind.ButtonDown or InputEventKind.ButtonUp)
        {
            w.WriteString("button", e.Button.ToString());
        }

        if (e.Kind is InputEventKind.VerticalWheel or InputEventKind.HorizontalWheel)
        {
            w.WriteNumber("wheelDelta", e.WheelDelta);
        }

        w.WriteString("pressed", e.PressedButtons.ToString());
        w.WriteString("origin", e.Origin.ToString());
        w.WriteEndObject();
    }

    private static void WriteNumbers(Utf8JsonWriter w, string name, IReadOnlyDictionary<string, double> values)
    {
        w.WriteStartObject(name);
        foreach (var (key, value) in values.OrderBy(v => v.Key, StringComparer.Ordinal))
        {
            w.WriteNumber(key, Round(value));
        }

        w.WriteEndObject();
    }

    private static void WriteNullable(Utf8JsonWriter w, string name, double? value)
    {
        if (value is { } v)
        {
            w.WriteNumber(name, Round(v));
        }
        else
        {
            w.WriteNull(name);
        }
    }

    private static void WriteNullable(Utf8JsonWriter w, string name, int? value)
    {
        if (value is { } v)
        {
            w.WriteNumber(name, v);
        }
        else
        {
            w.WriteNull(name);
        }
    }

    private static void WriteNullable(Utf8JsonWriter w, string name, bool? value)
    {
        if (value is { } v)
        {
            w.WriteBoolean(name, v);
        }
        else
        {
            w.WriteNull(name);
        }
    }

    private static double Round(double value) => Math.Round(value, 3);
}
