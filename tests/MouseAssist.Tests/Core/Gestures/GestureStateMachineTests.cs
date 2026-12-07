using MouseAssist.Core.Gestures;
using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Core.Gestures;

public sealed class GestureStateMachineTests
{
    private static readonly ClickStabilizationOptions Hold = new(HoldRadius: 6, HoldTime: TimeSpan.FromMilliseconds(300), ReleaseHoldTime: TimeSpan.Zero);

    private static InputSequenceBuilder Start() => new(new ScreenPoint(100, 100));

    private static IEnumerable<InputEvent> Buttons(IEnumerable<InputEvent> events) =>
        events.Where(e => e.Kind is InputEventKind.ButtonDown or InputEventKind.ButtonUp);

    [Fact]
    public void Disabled_passes_everything_unchanged()
    {
        var input = Start().ClickWithDrift(3, 2, TimeSpan.FromMilliseconds(120)).Build();

        var result = GestureReplay.Run(input, ClickStabilizationOptions.Off);

        Assert.Equal(input, result.Output);
        Assert.Equal(0, result.SuppressedMoves);
    }

    [Fact]
    public void Small_drift_during_click_is_held_so_up_lands_on_down_position()
    {
        var input = Start().ClickWithDrift(4, 3, TimeSpan.FromMilliseconds(150)).Build();

        var result = GestureReplay.Run(input, Hold);

        var buttons = Buttons(result.Output).ToArray();
        Assert.Equal(2, buttons.Length);
        Assert.Equal(buttons[0].Position, buttons[1].Position);
        Assert.True(result.SuppressedMoves > 0);
    }

    [Fact]
    public void Intentional_drag_is_released_without_jump()
    {
        var input = Start().Drag(new ScreenPoint(220, 100), TimeSpan.FromMilliseconds(200), steps: 20).Build();
        var maxStep = input.Zip(input.Skip(1)).Max(p => p.First.Position.DistanceTo(p.Second.Position));

        var result = GestureReplay.Run(input, Hold);

        var moves = result.Output.Where(e => e.Kind == InputEventKind.Move).Select(e => e.Position).Prepend(new ScreenPoint(100, 100)).ToArray();
        Assert.All(moves.Zip(moves.Skip(1)), p => Assert.True(p.First.DistanceTo(p.Second) <= maxStep + 0.001));
        Assert.True(result.Output[^1].Position.X > 200, "Ziehen muss möglich bleiben.");
        Assert.True(result.Output[^1].Position.X < 220, "Zurückgehaltene Strecke wird nicht nachgeholt.");
    }

    [Fact]
    public void Slow_small_drag_is_released_after_hold_time()
    {
        var input = Start().Down().Wait(350).MoveBy(2, 0).MoveBy(2, 0).Up().Build();

        var result = GestureReplay.Run(input, Hold);

        Assert.Equal(0, result.SuppressedMoves);
        Assert.Equal(new ScreenPoint(104, 100), Buttons(result.Output).Last().Position);
    }

    [Fact]
    public void Release_hold_keeps_second_click_of_double_click_on_the_spot()
    {
        var options = Hold with { ReleaseHoldTime = TimeSpan.FromMilliseconds(200) };
        var input = Start().Click().Wait(40).MoveBy(3, 2).Wait(40).Click().Build();

        var downs = Buttons(GestureReplay.Run(input, options).Output).Where(e => e.Kind == InputEventKind.ButtonDown).ToArray();

        Assert.Equal(downs[0].Position, downs[1].Position);
    }

    [Fact]
    public void Separate_clicks_with_real_movement_are_not_pulled_together()
    {
        var options = Hold with { ReleaseHoldTime = TimeSpan.FromMilliseconds(200) };
        var input = Start().Click().Wait(40).MoveBy(30, 0).Wait(40).Click().Build();

        var downs = Buttons(GestureReplay.Run(input, options).Output).Where(e => e.Kind == InputEventKind.ButtonDown).ToArray();

        Assert.True(downs[0].Position.DistanceTo(downs[1].Position) > 20);
    }

    [Fact]
    public void Every_button_event_is_passed_in_order_with_consistent_state()
    {
        var input = Start()
            .ClickWithDrift(2, 2, TimeSpan.FromMilliseconds(80))
            .Down(MouseButton.Right).MoveBy(3, 0).Up(MouseButton.Right)
            .Down().Down(MouseButton.Right).MoveBy(2, 1).Up().Up(MouseButton.Right)
            .Wheel(120)
            .Build();

        var output = GestureReplay.Run(input, Hold with { ReleaseHoldTime = TimeSpan.FromMilliseconds(100) }).Output;

        Assert.Equal(
            Buttons(input).Select(e => (e.Kind, e.Button, e.PressedButtons)),
            Buttons(output).Select(e => (e.Kind, e.Button, e.PressedButtons)));
        Assert.Contains(output, e => e.Kind == InputEventKind.VerticalWheel);
    }

    [Fact]
    public void Second_button_during_press_ends_stabilization()
    {
        var machine = new GestureStateMachine(Hold);
        var t = MonotonicTimestamp.Zero;
        machine.Process(InputEvent.ButtonDown(t, new ScreenPoint(0, 0), MouseButton.Left, PressedButtons.Left));
        machine.Process(InputEvent.ButtonDown(t, new ScreenPoint(0, 0), MouseButton.Right, PressedButtons.Left | PressedButtons.Right));

        Assert.Equal(GestureState.Dragging, machine.State);
        Assert.Equal(GestureDecision.Pass, machine.Process(InputEvent.Move(t, new ScreenPoint(1, 0), PressedButtons.Left | PressedButtons.Right)));
    }

    [Fact]
    public void New_options_apply_only_after_the_gesture()
    {
        var machine = new GestureStateMachine(Hold);
        var t = MonotonicTimestamp.Zero;
        machine.Process(InputEvent.ButtonDown(t, new ScreenPoint(0, 0), MouseButton.Left, PressedButtons.Left));

        machine.Configure(ClickStabilizationOptions.Off);

        Assert.Equal(Hold, machine.Options);
        Assert.Equal(GestureDecision.SuppressMove, machine.Process(InputEvent.Move(t, new ScreenPoint(2, 0), PressedButtons.Left)));
        machine.Process(InputEvent.ButtonUp(t, new ScreenPoint(0, 0), MouseButton.Left, PressedButtons.None));
        Assert.Equal(ClickStabilizationOptions.Off, machine.Options);
    }

    [Fact]
    public void Reset_stops_holding_immediately()
    {
        var machine = new GestureStateMachine(Hold);
        var t = MonotonicTimestamp.Zero;
        machine.Process(InputEvent.ButtonDown(t, new ScreenPoint(0, 0), MouseButton.Left, PressedButtons.Left));

        machine.Reset();

        Assert.Equal(GestureState.Idle, machine.State);
        Assert.Equal(GestureDecision.Pass, machine.Process(InputEvent.Move(t, new ScreenPoint(2, 0), PressedButtons.Left)));
    }
}
