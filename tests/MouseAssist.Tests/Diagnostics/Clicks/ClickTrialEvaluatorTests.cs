using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Clicks;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Clicks;

public class ClickTrialEvaluatorTests
{
    private static ClickTrialOutcome Outcome(ClickTaskKind kind, IReadOnlyList<InputEvent> events) =>
        ClickTrialEvaluator.Evaluate(kind, Target, events, Thresholds).Outcome;

    // --- Einzelklick ---

    [Fact]
    public void SingleClick_success()
    {
        var evaluation = ClickTrialEvaluator.Evaluate(ClickTaskKind.SingleClick, Target, AtTarget().Click().Build(), Thresholds);

        Assert.Equal(ClickTrialOutcome.Success, evaluation.Outcome);
        Assert.Equal(1, evaluation.LeftPressCount);
        Assert.Equal(0, evaluation.MaxDrift);
        Assert.Null(evaluation.DownToDownInterval);
    }

    [Fact]
    public void SingleClick_small_drift_within_threshold_is_success()
    {
        Assert.Equal(ClickTrialOutcome.Success, Outcome(ClickTaskKind.SingleClick, AtTarget().ClickWithDrift(4, 0, TimeSpan.FromMilliseconds(90)).Build()));
    }

    [Fact]
    public void SingleClick_drift_beyond_drag_threshold_is_drag()
    {
        Assert.Equal(ClickTrialOutcome.DragTriggered, Outcome(ClickTaskKind.SingleClick, AtTarget().ClickWithDrift(5, 0, TimeSpan.FromMilliseconds(90)).Build()));
    }

    [Fact]
    public void SingleClick_down_outside_target_is_miss()
    {
        Assert.Equal(ClickTrialOutcome.MissedTarget, Outcome(ClickTaskKind.SingleClick, At(99, 150).Click().Build()));
    }

    [Fact]
    public void SingleClick_release_outside_target_without_drag_is_slip()
    {
        // Down am letzten Pixel, 2 px Drift nach rechts: unter der Drag-Schwelle, aber außerhalb des Ziels
        Assert.Equal(ClickTrialOutcome.ReleasedOutsideTarget, Outcome(ClickTaskKind.SingleClick, At(199, 150).ClickWithDrift(2, 0, TimeSpan.FromMilliseconds(80)).Build()));
    }

    [Fact]
    public void SingleClick_with_second_click_is_extra_clicks()
    {
        Assert.Equal(ClickTrialOutcome.ExtraClicks, Outcome(ClickTaskKind.SingleClick, AtTarget().Click().Wait(700).Click().Build()));
    }

    [Fact]
    public void Right_click_is_wrong_button()
    {
        Assert.Equal(ClickTrialOutcome.WrongButton, Outcome(ClickTaskKind.SingleClick, AtTarget().Click(MouseButton.Right).Build()));
    }

    [Fact]
    public void No_events_is_no_click()
    {
        Assert.Equal(ClickTrialOutcome.NoClick, Outcome(ClickTaskKind.SingleClick, []));
    }

    [Fact]
    public void Unreleased_press_is_reported()
    {
        Assert.Equal(ClickTrialOutcome.PressNotReleased, Outcome(ClickTaskKind.SingleClick, AtTarget().Down().Build()));
    }

    // --- Doppelklick ---

    [Fact]
    public void DoubleClick_success_with_metrics()
    {
        var events = AtTarget().DoubleClick(TimeSpan.FromMilliseconds(150), hold: TimeSpan.FromMilliseconds(80)).Build();

        var evaluation = ClickTrialEvaluator.Evaluate(ClickTaskKind.DoubleClick, Target, events, Thresholds);

        Assert.Equal(ClickTrialOutcome.Success, evaluation.Outcome);
        Assert.Equal(TimeSpan.FromMilliseconds(230), evaluation.DownToDownInterval);
        Assert.Equal(TimeSpan.FromMilliseconds(150), evaluation.UpToDownGap);
        Assert.Equal(0, evaluation.SecondClickOffset);
        Assert.True(evaluation.FormsSystemDoubleClick);
    }

    [Fact]
    public void DoubleClick_too_slow()
    {
        // Down1 → Down2 = 80 + 420 = 500 ms = Doppelklickzeit → zu langsam
        var events = AtTarget().DoubleClick(TimeSpan.FromMilliseconds(420)).Build();

        Assert.Equal(ClickTrialOutcome.TooSlowForDoubleClick, Outcome(ClickTaskKind.DoubleClick, events));
    }

    [Fact]
    public void DoubleClick_second_click_too_far()
    {
        var events = AtTarget().Click().Wait(100).MoveBy(3, 0).Click().Build();

        Assert.Equal(ClickTrialOutcome.TooFarForDoubleClick, Outcome(ClickTaskKind.DoubleClick, events));
    }

    [Fact]
    public void DoubleClick_single_click_only()
    {
        Assert.Equal(ClickTrialOutcome.MissingSecondClick, Outcome(ClickTaskKind.DoubleClick, AtTarget().Click().Build()));
    }

    [Fact]
    public void DoubleClick_with_drag_in_second_press()
    {
        var events = AtTarget().Click().Wait(100).ClickWithDrift(0, 8, TimeSpan.FromMilliseconds(80)).Build();

        Assert.Equal(ClickTrialOutcome.DragTriggered, Outcome(ClickTaskKind.DoubleClick, events));
    }

    [Fact]
    public void DoubleClick_followed_by_third_click_is_extra()
    {
        var events = AtTarget().DoubleClick(TimeSpan.FromMilliseconds(100)).Wait(100).Click().Build();

        Assert.Equal(ClickTrialOutcome.ExtraClicks, Outcome(ClickTaskKind.DoubleClick, events));
    }

    // --- Getrennte Klicks ---

    [Fact]
    public void SeparateClicks_success_when_not_merged()
    {
        var evaluation = ClickTrialEvaluator.Evaluate(ClickTaskKind.SeparateClicks, Target, AtTarget().Click().Wait(800).Click().Build(), Thresholds);

        Assert.Equal(ClickTrialOutcome.Success, evaluation.Outcome);
        Assert.False(evaluation.FormsSystemDoubleClick);
    }

    [Fact]
    public void SeparateClicks_merged_into_double_click()
    {
        Assert.Equal(ClickTrialOutcome.MergedIntoDoubleClick, Outcome(ClickTaskKind.SeparateClicks, AtTarget().Click().Wait(300).Click().Build()));
    }

    [Fact]
    public void SeparateClicks_depend_on_thresholds()
    {
        // Mit längerer Doppelklickzeit (Kandidat einer Doppelklickhilfe) verschmelzen dieselben Klicks.
        var events = AtTarget().Click().Wait(800).Click().Build();
        var longer = new GestureThresholds(TimeSpan.FromMilliseconds(1000), 4, 4, 4, 4);

        Assert.Equal(ClickTrialOutcome.MergedIntoDoubleClick, ClickTrialEvaluator.Evaluate(ClickTaskKind.SeparateClicks, Target, events, longer).Outcome);
    }

    [Fact]
    public void SeparateClicks_second_click_outside_target_is_miss()
    {
        var events = AtTarget().Click().Wait(800).MoveTo(new ScreenPoint(300, 300)).Click().Build();

        Assert.Equal(ClickTrialOutcome.MissedTarget, Outcome(ClickTaskKind.SeparateClicks, events));
    }
}
