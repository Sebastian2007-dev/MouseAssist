using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.RawInput;

namespace MouseAssist.Tests.Diagnostics.RawInput;

public sealed class RawInputAnalysisTests
{
    private static readonly DeviceId Mouse = new("raw-1");

    private static RawMouseSample At(double ms, int dx = 1, RawButtons buttons = RawButtons.None, DeviceId? device = null) =>
        new(MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), device ?? Mouse, dx, 0, buttons);

    [Fact]
    public void Rate_from_continuous_movement_ignores_pauses()
    {
        var samples = Enumerable.Range(0, 100).Select(i => At(i)).Concat(Enumerable.Range(0, 100).Select(i => At(1000 + i)));

        var stats = Assert.Single(RawInputAnalysis.Compute(samples));

        Assert.Equal(1000, stats.RateHz!.Value, 1);
        Assert.Equal(200, stats.Counts);
    }

    [Fact]
    public void Too_little_movement_gives_no_rate() =>
        Assert.Null(Assert.Single(RawInputAnalysis.Compute(Enumerable.Range(0, 10).Select(i => At(i * 8)))).RateHz);

    [Fact]
    public void Bounce_and_short_press_are_counted_per_button()
    {
        var samples = new[]
        {
            At(0, 0, RawButtons.LeftDown), At(90, 0, RawButtons.LeftUp),
            At(105, 0, RawButtons.LeftDown), At(110, 0, RawButtons.LeftUp),   // erneut nach 15 ms, Druck 5 ms
            At(400, 0, RawButtons.LeftDown), At(480, 0, RawButtons.LeftUp),   // normaler Doppelklick-Abstand
            At(500, 0, RawButtons.RightDown | RawButtons.LeftDown), At(560, 0, RawButtons.RightUp | RawButtons.LeftUp),
        };

        var stats = Assert.Single(RawInputAnalysis.Compute(samples));

        Assert.Equal(5, stats.Presses);
        Assert.Equal(2, stats.Bounces);       // 15 ms und 20 ms nach Up
        Assert.Equal(1, stats.ShortPresses);
        Assert.Contains(RawInputAnalysis.Describe([stats]), l => l.Contains("prellende", StringComparison.Ordinal));
    }

    [Fact]
    public void Injected_reports_are_separate()
    {
        var samples = Enumerable.Range(0, 30).Select(i => At(i)).Append(new RawMouseSample(MonotonicTimestamp.Zero, null, 5, 0, RawButtons.None));

        var stats = RawInputAnalysis.Compute(samples);

        Assert.Equal(2, stats.Count);
        Assert.Contains(RawInputAnalysis.Describe(stats), l => l.StartsWith("Eingespeiste", StringComparison.Ordinal));
        Assert.Contains(RawInputAnalysis.Describe(stats), l => l.StartsWith("Maus 1", StringComparison.Ordinal));
    }

    [Fact]
    public void No_reports_explains_what_to_do() =>
        Assert.Single(RawInputAnalysis.Describe([]));
}
