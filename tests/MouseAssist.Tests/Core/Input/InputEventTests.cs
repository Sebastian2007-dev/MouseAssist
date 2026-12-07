using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Core.Input;

public class InputEventTests
{
    private static readonly MonotonicTimestamp T = new(1_000);
    private static readonly ScreenPoint P = new(10, 20);

    [Fact]
    public void ButtonDown_carries_button_and_state()
    {
        var e = InputEvent.ButtonDown(T, P, MouseButton.Left, PressedButtons.Left);

        Assert.Equal(InputEventKind.ButtonDown, e.Kind);
        Assert.Equal(MouseButton.Left, e.Button);
        Assert.Equal(PressedButtons.Left, e.PressedButtons);
        Assert.Equal(InputOrigin.Physical, e.Origin);
        Assert.Null(e.Device);
    }

    [Fact]
    public void ButtonDown_requires_button_in_pressed_state()
    {
        Assert.Throws<ArgumentException>(() => InputEvent.ButtonDown(T, P, MouseButton.Left, PressedButtons.Right));
    }

    [Fact]
    public void ButtonUp_requires_button_released_in_state()
    {
        Assert.Throws<ArgumentException>(() => InputEvent.ButtonUp(T, P, MouseButton.Left, PressedButtons.Left));
    }

    [Fact]
    public void ButtonUp_may_leave_other_buttons_pressed()
    {
        var e = InputEvent.ButtonUp(T, P, MouseButton.Left, PressedButtons.Right);

        Assert.Equal(PressedButtons.Right, e.PressedButtons);
    }

    [Theory]
    [InlineData(MouseButton.None)]
    [InlineData((MouseButton)99)]
    public void Down_and_up_reject_missing_or_unknown_button(MouseButton button)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InputEvent.ButtonDown(T, P, button, PressedButtons.Left));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputEvent.ButtonUp(T, P, button, PressedButtons.None));
    }

    [Fact]
    public void Wheel_requires_nonzero_delta_and_sets_kind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InputEvent.Wheel(T, P, 0));
        Assert.Equal(InputEventKind.VerticalWheel, InputEvent.Wheel(T, P, -120).Kind);
        Assert.Equal(InputEventKind.HorizontalWheel, InputEvent.Wheel(T, P, 120, horizontal: true).Kind);
    }

    [Fact]
    public void Origin_and_device_are_kept()
    {
        var device = new DeviceId("mouse-1");
        var e = InputEvent.Move(T, P, origin: InputOrigin.SelfInjected, device: device);

        Assert.Equal(InputOrigin.SelfInjected, e.Origin);
        Assert.Equal(device, e.Device);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void DeviceId_rejects_blank_value(string value)
    {
        Assert.Throws<ArgumentException>(() => new DeviceId(value));
    }

    [Fact]
    public void Events_with_same_values_are_equal()
    {
        Assert.Equal(InputEvent.Move(T, P), InputEvent.Move(T, P));
    }

    [Theory]
    [InlineData(MouseButton.Left, PressedButtons.Left | PressedButtons.Middle, true)]
    [InlineData(MouseButton.Right, PressedButtons.Left, false)]
    [InlineData(MouseButton.None, PressedButtons.Left, false)]
    public void PressedButtons_contains_button(MouseButton button, PressedButtons pressed, bool expected)
    {
        Assert.Equal(expected, pressed.Contains(button));
    }
}
