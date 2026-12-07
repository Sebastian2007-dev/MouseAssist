using System.Text;
using System.Text.Json;
using MouseAssist.Diagnostics.Reporting;
using static MouseAssist.Tests.Diagnostics.Reporting.ReportTestData;

namespace MouseAssist.Tests.Diagnostics.Reporting;

public class TrialRowsTests
{
    [Fact]
    public void Click_rows_carry_task_outcome_and_metrics()
    {
        var rows = SampleClickRows();

        var single = rows[1];
        Assert.Equal(TaskKeys.SingleClick, single.Task);
        Assert.Equal("Success", single.Outcome);
        Assert.True(single.IsSuccess);
        Assert.Equal(300, single.Metrics[MetricKeys.AcquisitionMs]);
        Assert.Equal(0, single.Metrics[MetricKeys.MaxDriftPx]);
        Assert.Equal(48, single.Conditions["targetSizeDip"]);

        var doubleClick = rows[5];
        Assert.Equal(TaskKeys.DoubleClick, doubleClick.Task);
        Assert.Equal(200, doubleClick.Metrics[MetricKeys.DownToDownMs]);
        Assert.Equal(120, doubleClick.Metrics[MetricKeys.UpToDownMs]);
    }

    [Fact]
    public void Skipped_row_has_no_outcome_and_no_metrics()
    {
        var skipped = SampleClickRows()[4];

        Assert.True(skipped.Skipped);
        Assert.Null(skipped.Outcome);
        Assert.Null(skipped.IsSuccess);
        Assert.Empty(skipped.Metrics);
        Assert.False(skipped.IsValid);
    }
}

public class TaskStatisticsTests
{
    [Fact]
    public void Practice_excluded_and_skips_counted_separately()
    {
        var single = TaskStatistics.Compute(SampleClickRows()).Single(s => s.Task == TaskKeys.SingleClick);

        Assert.Equal(3, single.ValidTrials);
        Assert.Equal(1, single.SkippedTrials);
        Assert.Equal(1, single.PracticeTrials);
        Assert.Equal(2, single.Successes);
        Assert.Equal(1, single.Errors);
        Assert.Equal(1.0 / 3, single.ErrorRate!.Value, 10);
        Assert.Equal(1, single.ErrorCounts["DragTriggered"]);
    }

    [Fact]
    public void Metric_distribution_uses_all_valid_trials()
    {
        var single = TaskStatistics.Compute(SampleClickRows()).Single(s => s.Task == TaskKeys.SingleClick);

        var drift = single.Metrics[MetricKeys.MaxDriftPx];
        Assert.Equal(3, drift.Count); // ohne Übung (10 px)
        Assert.Equal(2, drift.Median);
        Assert.Equal(8, drift.Max);
        Assert.Equal(2, single.SuccessDurationMs!.Count);
    }

    [Fact]
    public void Tasks_are_ordered_by_battery_order()
    {
        var tasks = TaskStatistics.Compute(SampleClickRows()).Select(s => s.Task);

        Assert.Equal([TaskKeys.SingleClick, TaskKeys.DoubleClick], tasks);
    }

    [Fact]
    public void Task_without_valid_trials_has_no_error_rate()
    {
        var rows = SampleClickRows().Where(r => r.Task == TaskKeys.SingleClick && !r.IsValid);

        var stats = TaskStatistics.Compute(rows).Single();

        Assert.Equal(0, stats.ValidTrials);
        Assert.Null(stats.ErrorRate);
        Assert.Empty(stats.Metrics);
    }
}

public class ReportWriterTests
{
    [Fact]
    public void Json_contains_schema_statistics_and_relative_times()
    {
        using var doc = JsonDocument.Parse(WriteJson(includeRawEvents: false));
        var root = doc.RootElement;

        Assert.Equal(DiagnosticReport.SchemaVersion, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("P01", root.GetProperty("pilot").GetProperty("testId").GetString());
        Assert.Equal(-1920, root.GetProperty("environment").GetProperty("virtualScreenPx").GetProperty("left").GetInt32());

        var single = root.GetProperty("statistics")[0];
        Assert.Equal("click.single", single.GetProperty("task").GetString());
        Assert.Equal(8, single.GetProperty("metrics").GetProperty("maxDriftPx").GetProperty("max").GetDouble());

        var trials = root.GetProperty("sessions")[0].GetProperty("trials");
        Assert.Equal(0, trials[0].GetProperty("startMs").GetDouble());
        Assert.Equal(2000, trials[1].GetProperty("startMs").GetDouble());
        Assert.Equal(JsonValueKind.Null, trials[4].GetProperty("outcome").ValueKind);
        Assert.False(trials[1].TryGetProperty("events", out _));
    }

    [Fact]
    public void Json_raw_events_only_when_requested_and_relative_to_trial_start()
    {
        using var doc = JsonDocument.Parse(WriteJson(includeRawEvents: true));

        var events = doc.RootElement.GetProperty("sessions")[0].GetProperty("trials")[1].GetProperty("events");
        Assert.Equal(2, events.GetArrayLength());
        Assert.Equal(300, events[0].GetProperty("tMs").GetDouble());
        Assert.Equal("ButtonDown", events[0].GetProperty("kind").GetString());
        Assert.Equal("Left", events[0].GetProperty("button").GetString());
    }

    [Fact]
    public void Csv_has_one_line_per_trial_with_invariant_numbers()
    {
        var lines = WriteCsv(ReportTestData.SampleReport()).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(7, lines.Length); // Kopf + 6 Versuche
        var header = lines[0].Split(',');
        Assert.Contains("cond.targetSizeDip", header);
        Assert.Contains(MetricKeys.MaxDriftPx, header);

        var doubleClick = lines[6].Split(',');
        Assert.Equal("200", doubleClick[Array.IndexOf(header, MetricKeys.DownToDownMs)]);
        Assert.Equal("click.double", doubleClick[Array.IndexOf(header, "task")]);
        Assert.Equal(string.Empty, lines[5].Split(',')[Array.IndexOf(header, "outcome")]);
    }

    [Fact]
    public void Csv_quotes_values_with_separators()
    {
        var csv = WriteCsv(ReportTestData.SampleReport(new PilotInfo { TestId = "P,\"1\"" }));

        Assert.Contains("\"P,\"\"1\"\"\"", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void Baseline_markdown_follows_report_template()
    {
        using var writer = new StringWriter();
        BaselineReportWriter.Write(ReportTestData.SampleReport(), writer);
        var md = writer.ToString();

        Assert.Contains("# Baseline-Bericht P01", md, StringComparison.Ordinal);
        Assert.Contains("| Einzelklick | 3 | 1 | 33,3 % | 1 |", md, StringComparison.Ordinal);
        Assert.Contains("| Einzelklick | Klickdrift max. (px) | 3 | 2 |", md, StringComparison.Ordinal);
        Assert.Contains("Entscheidung (behalten/anpassen/verwerfen): ___", md, StringComparison.Ordinal);
        Assert.Contains("Skalierung 150 %", md, StringComparison.Ordinal);
    }

    private static string WriteJson(bool includeRawEvents)
    {
        using var stream = new MemoryStream();
        ReportJsonWriter.Write(ReportTestData.SampleReport(), stream, includeRawEvents);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string WriteCsv(DiagnosticReport report)
    {
        using var writer = new StringWriter();
        ReportCsvWriter.WriteTrials(report, writer);
        return writer.ToString();
    }
}
