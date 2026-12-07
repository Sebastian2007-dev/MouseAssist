using MouseAssist.Diagnostics.Clicks;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Clicks;

public class ClickTrialCompletionTests
{
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);

    [Fact]
    public void Single_click_completes_after_settle_time()
    {
        var events = AtTarget().Click().Build(); // Up bei 80 ms

        Assert.False(ClickTrialCompletion.IsComplete(ClickTaskKind.SingleClick, events, Ms(579), Thresholds, Settle));
        Assert.True(ClickTrialCompletion.IsComplete(ClickTaskKind.SingleClick, events, Ms(580), Thresholds, Settle));
    }

    [Fact]
    public void Double_click_task_waits_for_second_click()
    {
        Assert.False(ClickTrialCompletion.IsComplete(ClickTaskKind.DoubleClick, AtTarget().Click().Build(), Ms(10_000), Thresholds, Settle));
    }

    [Fact]
    public void Pressed_button_blocks_completion()
    {
        var events = AtTarget().Click().Wait(600).Down().Build();

        Assert.False(ClickTrialCompletion.IsComplete(ClickTaskKind.SingleClick, events, Ms(10_000), Thresholds, Settle));
    }

    [Fact]
    public void No_events_never_complete()
    {
        Assert.False(ClickTrialCompletion.IsComplete(ClickTaskKind.SingleClick, [], Ms(10_000), Thresholds, Settle));
    }
}
