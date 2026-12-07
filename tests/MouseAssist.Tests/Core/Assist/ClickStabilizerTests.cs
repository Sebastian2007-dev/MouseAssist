using MouseAssist.Core.Assist;
using MouseAssist.Core.Gestures;
using MouseAssist.Core.Input;

namespace MouseAssist.Tests.Core.Assist;

public sealed class ClickStabilizerTests
{
    private static ClickStabilizer Active(int radius = 5, int holdMs = 300, int releaseMs = 0)
    {
        var s = new ClickStabilizer();
        s.Request(new ClickHold(radius, holdMs, releaseMs).ToOptions());
        return s;
    }

    [Fact]
    public void Small_wobble_after_down_is_suppressed_until_radius_exceeded()
    {
        var s = Active();
        s.Button(MouseButton.Left, down: true, 100, 100, 1000);

        Assert.True(s.ShouldSuppressMove(103, 100, 1010));
        // Zeiger steht noch bei 100; Hook meldet Zeiger + Bewegung, aufsummiert 3 + 3 = 6 > 5.
        Assert.False(s.ShouldSuppressMove(103, 100, 1020));
        Assert.Equal(GestureState.Dragging, s.State);
    }

    [Fact]
    public void Hold_ends_after_hold_time()
    {
        var s = Active(holdMs: 200);
        s.Button(MouseButton.Left, down: true, 0, 0, 5000);

        Assert.True(s.ShouldSuppressMove(1, 0, 5100));
        Assert.False(s.ShouldSuppressMove(1, 0, 5200));
    }

    [Fact]
    public void Off_and_idle_never_suppress()
    {
        var s = new ClickStabilizer();
        s.Button(MouseButton.Left, down: true, 0, 0, 0);
        Assert.False(s.ShouldSuppressMove(1, 0, 10));

        var active = Active();
        Assert.False(active.ShouldSuppressMove(1, 0, 10));
    }

    [Fact]
    public void Options_change_only_after_the_gesture()
    {
        var s = Active();
        s.Button(MouseButton.Left, down: true, 0, 0, 0);
        s.Request(ClickStabilizationOptions.Off);

        Assert.True(s.ShouldSuppressMove(1, 0, 10));
        s.Button(MouseButton.Left, down: false, 0, 0, 50);
        s.Button(MouseButton.Left, down: true, 0, 0, 900);
        Assert.False(s.ShouldSuppressMove(1, 0, 910));
    }

    [Fact]
    public void Inconsistent_reports_are_ignored()
    {
        var s = Active();
        // Up ohne Down (Dienst startete bei gedrückter Taste), doppeltes Down.
        s.Button(MouseButton.Left, down: false, 0, 0, 0);
        s.Button(MouseButton.Left, down: true, 0, 0, 10);
        s.Button(MouseButton.Left, down: true, 0, 0, 20);

        Assert.Equal(PressedButtons.Left, s.Pressed);
        Assert.True(s.ShouldSuppressMove(1, 0, 30));
        s.Button(MouseButton.Left, down: false, 0, 0, 40);
        Assert.Equal(PressedButtons.None, s.Pressed);
    }

    [Fact]
    public void Release_hold_keeps_second_click_in_place()
    {
        var s = Active(releaseMs: 250);
        s.Button(MouseButton.Left, down: true, 0, 0, 0);
        s.Button(MouseButton.Left, down: false, 0, 0, 80);

        Assert.True(s.ShouldSuppressMove(2, 2, 150));
        Assert.False(s.ShouldSuppressMove(2, 2, 400));
        Assert.Equal(GestureState.Idle, s.State);
    }

    [Fact]
    public void Hook_time_wraparound_continues_monotonic()
    {
        var s = Active(holdMs: 200);
        s.Button(MouseButton.Left, down: true, 0, 0, uint.MaxValue - 50);

        Assert.True(s.ShouldSuppressMove(1, 0, uint.MaxValue));
        Assert.True(s.ShouldSuppressMove(1, 0, 100));   // 151 ms nach Down
        Assert.False(s.ShouldSuppressMove(1, 0, 160));  // 211 ms
    }

    [Fact]
    public void Reset_releases_immediately_but_keeps_button_state()
    {
        var s = Active();
        s.Button(MouseButton.Left, down: true, 0, 0, 0);
        s.Reset();

        Assert.False(s.ShouldSuppressMove(1, 0, 10));
        Assert.Equal(PressedButtons.Left, s.Pressed);
    }

    [Theory]
    [InlineData(1, 300, 0, false)]
    [InlineData(5, 300, 0, true)]
    [InlineData(5, 700, 0, false)]
    [InlineData(5, 300, 600, false)]
    public void Click_hold_validity(int radius, int hold, int release, bool valid)
    {
        var profile = AssistProfile.Off with { Enabled = true, Click = new ClickHold(radius, hold, release) };
        Assert.Equal(valid, profile.IsValid);
        Assert.Equal(valid, profile.IsActive);
    }
}
