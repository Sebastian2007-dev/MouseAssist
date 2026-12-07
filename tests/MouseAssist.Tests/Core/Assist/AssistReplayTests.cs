using MouseAssist.Core.Assist;
using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Recommendations;
using MouseAssist.Diagnostics.Reporting;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;
using static MouseAssist.Tests.Diagnostics.RowFactory;

namespace MouseAssist.Tests.Core.Assist;

public sealed class AssistReplayTests
{
    private static readonly AssistProfile Hold = AssistProfile.Off with { Enabled = true, Click = new ClickHold(10, 500) };

    [Fact]
    public void Slipping_click_would_succeed_with_click_hold()
    {
        var events = new InputSequenceBuilder(new ScreenPoint(195, 150)).ClickWithDrift(8, 0, TimeSpan.FromMilliseconds(120)).Build();
        Assert.NotEqual(ClickTrialOutcome.Success, ClickTrialEvaluator.Evaluate(ClickTaskKind.SingleClick, Target, events, Thresholds).Outcome);

        var replayed = AssistReplay.Run(events, Hold);

        var evaluation = ClickTrialEvaluator.Evaluate(ClickTaskKind.SingleClick, Target, replayed, Thresholds);
        Assert.Equal(ClickTrialOutcome.Success, evaluation.Outcome);
        Assert.Equal(new ScreenPoint(195, 150), replayed[^1].Position);
    }

    [Fact]
    public void Intentional_drag_still_moves_but_loses_the_held_radius()
    {
        var start = new ScreenPoint(100, 100);
        var events = new InputSequenceBuilder(start).Drag(new ScreenPoint(300, 100), TimeSpan.FromMilliseconds(400), steps: 20).Build();

        var replayed = AssistReplay.Run(events, Hold);

        var up = replayed.Last(e => e.Kind == InputEventKind.ButtonUp);
        Assert.InRange(up.Position.X, 289, 291);   // erste 10 px zurückgehalten, danach 1:1
        Assert.Equal(events.Count(e => e.Kind != InputEventKind.Move), replayed.Count(e => e.Kind != InputEventKind.Move));
    }

    [Fact]
    public void Gain_scales_the_path()
    {
        var events = new InputSequenceBuilder(new ScreenPoint(0, 0)).MoveTo(new ScreenPoint(200, 0), TimeSpan.FromMilliseconds(200), 20).Build();

        var replayed = AssistReplay.Run(events, AssistProfile.Off with { Enabled = true, Gain = new DirectionalGain(Right: 1.5) });

        Assert.Equal(new ScreenPoint(295, 0), replayed[^1].Position);   // Start beim ersten Ereignis (10), dann 19 · 15
    }

    [Fact]
    public void Inactive_profile_returns_the_recording() =>
        Assert.Same(Array.Empty<InputEvent>(), AssistReplay.Run(Array.Empty<InputEvent>(), AssistProfile.Off));

    [Fact]
    public void Prediction_texts()
    {
        var measured = Many(8, TaskKeys.SingleClick, "Success").Concat(Many(2, TaskKeys.SingleClick, "DragTriggered")).ToArray();
        var replayed = Many(10, TaskKeys.SingleClick, "Success").ToArray();
        var clicks = OfflinePrediction.Describe(TestGrades.Clicks, measured, replayed)!;
        Assert.Equal("Klicken: Note 3,0 → 1,0", clicks.Text);
        Assert.True(OfflinePrediction.IsBetter(clicks));
        Assert.True(OfflinePrediction.IsWorse(OfflinePrediction.Describe(TestGrades.Clicks, replayed, measured)!));

        var aimBefore = Many(4, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, -30), (MetricKeys.Undershoot, 1))
            .Concat(Many(4, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 0))).ToArray();
        var aimAfter = Many(8, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 0)).ToArray();
        Assert.Equal("Zielen: saubere erste Bewegungen 50 % → 100 %", OfflinePrediction.Describe(TestGrades.Aim, aimBefore, aimAfter)!.Text);
    }
}
