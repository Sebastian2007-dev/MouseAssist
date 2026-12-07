using MouseAssist.Core.Input;

namespace MouseAssist.Tests.Core.Input;

public class ButtonStateTrackerTests
{
    [Fact]
    public void Press_and_release_update_state()
    {
        var tracker = new ButtonStateTracker();

        Assert.True(tracker.TryPress(MouseButton.Left, out var afterDown));
        Assert.Equal(PressedButtons.Left, afterDown);
        Assert.True(tracker.TryRelease(MouseButton.Left, out var afterUp));
        Assert.Equal(PressedButtons.None, afterUp);
        Assert.False(tracker.AnyPressed);
    }

    [Fact]
    public void Duplicate_press_is_rejected_without_state_change()
    {
        var tracker = new ButtonStateTracker();
        tracker.TryPress(MouseButton.Left, out _);

        Assert.False(tracker.TryPress(MouseButton.Left, out var after));
        Assert.Equal(PressedButtons.Left, after);
    }

    [Fact]
    public void Release_without_press_is_rejected()
    {
        var tracker = new ButtonStateTracker();

        Assert.False(tracker.TryRelease(MouseButton.Right, out var after));
        Assert.Equal(PressedButtons.None, after);
    }

    [Fact]
    public void Buttons_are_independent()
    {
        var tracker = new ButtonStateTracker();
        tracker.TryPress(MouseButton.Left, out _);
        tracker.TryPress(MouseButton.Right, out _);

        tracker.TryRelease(MouseButton.Left, out var after);

        Assert.Equal(PressedButtons.Right, after);
    }

    [Fact]
    public void None_button_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonStateTracker().TryPress(MouseButton.None, out _));
    }
}
