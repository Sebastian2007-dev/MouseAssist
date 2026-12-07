using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Reporting;

internal static class ReportTestData
{
    /// <summary>Versuch beginnt bei <paramref name="startMs"/>; Ereignisse werden um diesen Versatz verschoben erzeugt.</summary>
    public static TrialRecord<ClickTrialSpec, ScreenRect, ClickTrialEvaluation> ClickRecord(
        int index,
        ClickTaskKind kind,
        int startMs,
        Func<InputSequenceBuilder, InputSequenceBuilder> gesture,
        bool isPractice = false,
        bool skipped = false)
    {
        var builder = new InputSequenceBuilder(Target.Center, Ms(startMs));
        var events = skipped ? [] : gesture(builder.Wait(300)).Build();
        var end = Ms(startMs + 2000);
        var spec = new ClickTrialSpec(index, kind, isPractice, 48, 150, 0);
        return new(spec, Target, Ms(startMs), end, events, skipped, skipped ? null : ClickTrialEvaluator.Evaluate(kind, Target, events, Thresholds));
    }

    public static IReadOnlyList<TrialResultRow> SampleClickRows() => TrialRows.FromClicks(
    [
        ClickRecord(0, ClickTaskKind.SingleClick, 0, b => b.ClickWithDrift(10, 0, TimeSpan.FromMilliseconds(90)), isPractice: true),
        ClickRecord(1, ClickTaskKind.SingleClick, 2000, b => b.Click()),
        ClickRecord(2, ClickTaskKind.SingleClick, 4000, b => b.ClickWithDrift(2, 0, TimeSpan.FromMilliseconds(90))),
        ClickRecord(3, ClickTaskKind.SingleClick, 6000, b => b.ClickWithDrift(8, 0, TimeSpan.FromMilliseconds(90))),
        ClickRecord(4, ClickTaskKind.SingleClick, 8000, b => b, skipped: true),
        ClickRecord(5, ClickTaskKind.DoubleClick, 10000, b => b.DoubleClick(TimeSpan.FromMilliseconds(120))),
    ]);

    public static DiagnosticReport SampleReport(PilotInfo? pilot = null) => new(
        new DateTimeOffset(2026, 12, 7, 10, 30, 0, TimeSpan.FromHours(1)),
        "0.1.0",
        pilot ?? new PilotInfo { TestId = "P01", Condition = "A", Effort = 2 },
        new ReportEnvironment("Windows 11 Test", Thresholds, 1.5, 2, new ScreenRect(-1920, 0, 3840, 1080), 10, true, false),
        [new SessionReport("clicks", 42, "Finished", 6, SampleClickRows())]);
}
