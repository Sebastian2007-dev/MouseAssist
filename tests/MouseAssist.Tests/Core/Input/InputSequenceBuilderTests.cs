using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Core.Input;

public class InputSequenceBuilderTests
{
    [Fact]
    public void Click_produces_down_and_up_at_same_position_after_hold()
    {
        var events = new InputSequenceBuilder(new ScreenPoint(100, 100))
            .Click(hold: TimeSpan.FromMilliseconds(120))
            .Build();

        Assert.Collection(
            events,
            down =>
            {
                Assert.Equal(InputEventKind.ButtonDown, down.Kind);
                Assert.Equal(MonotonicTimestamp.Zero, down.Timestamp);
                Assert.Equal(PressedButtons.Left, down.PressedButtons);
            },
            up =>
            {
                Assert.Equal(InputEventKind.ButtonUp, up.Kind);
                Assert.Equal(TimeSpan.FromMilliseconds(120), up.Timestamp - events[0].Timestamp);
                Assert.Equal(new ScreenPoint(100, 100), up.Position);
                Assert.Equal(PressedButtons.None, up.PressedButtons);
            });
    }

    [Fact]
    public void Events_are_synthetic_by_default()
    {
        var events = new InputSequenceBuilder().Click().Build();

        Assert.All(events, e => Assert.Equal(InputOrigin.Synthetic, e.Origin));
    }

    [Fact]
    public void DoubleClick_gap_is_measured_from_first_up_to_second_down()
    {
        var events = new InputSequenceBuilder()
            .DoubleClick(TimeSpan.FromMilliseconds(200), hold: TimeSpan.FromMilliseconds(50))
            .Build();

        Assert.Equal(4, events.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(200), events[2].Timestamp - events[1].Timestamp);
        Assert.Equal(TimeSpan.FromMilliseconds(250), events[2].Timestamp - events[0].Timestamp); // Down1 → Down2
    }

    [Fact]
    public void ClickWithDrift_moves_while_pressed_and_releases_at_offset()
    {
        var events = new InputSequenceBuilder(new ScreenPoint(0, 0))
            .ClickWithDrift(6, 8, TimeSpan.FromMilliseconds(90), steps: 3)
            .Build();

        Assert.Equal(InputEventKind.ButtonDown, events[0].Kind);
        Assert.All(events.Skip(1).Take(3), m =>
        {
            Assert.Equal(InputEventKind.Move, m.Kind);
            Assert.Equal(PressedButtons.Left, m.PressedButtons);
        });
        Assert.Equal(new ScreenPoint(6, 8), events[^1].Position);
        Assert.Equal(TimeSpan.FromMilliseconds(90), events[^1].Timestamp - events[0].Timestamp);

        var maxDrift = events.Max(e => e.Position.DistanceTo(events[0].Position));
        Assert.Equal(10.0, maxDrift);
    }

    [Fact]
    public void Drag_ends_exactly_on_target_including_negative_coordinates()
    {
        var events = new InputSequenceBuilder(new ScreenPoint(10, 10))
            .Drag(new ScreenPoint(-1913, -7), TimeSpan.FromMilliseconds(700), steps: 7)
            .Build();

        var up = events[^1];
        Assert.Equal(InputEventKind.ButtonUp, up.Kind);
        Assert.Equal(new ScreenPoint(-1913, -7), up.Position);
        Assert.Equal(9, events.Count); // Down + 7 Moves + Up
    }

    [Fact]
    public void Timestamps_are_monotonic()
    {
        var events = new InputSequenceBuilder()
            .MoveTo(new ScreenPoint(50, 50), TimeSpan.FromMilliseconds(100), 5)
            .Click()
            .Wait(300)
            .Drag(new ScreenPoint(200, 50), TimeSpan.FromMilliseconds(400))
            .Wheel(-120)
            .Build();

        Assert.All(events.Zip(events.Skip(1)), pair => Assert.True(pair.Second.Timestamp >= pair.First.Timestamp));
    }

    [Fact]
    public void Multiple_buttons_are_tracked_independently()
    {
        var builder = new InputSequenceBuilder().Down(MouseButton.Left).Down(MouseButton.Right);
        Assert.Equal(PressedButtons.Left | PressedButtons.Right, builder.Pressed);

        builder.Up(MouseButton.Left);
        Assert.Equal(PressedButtons.Right, builder.Events[^1].PressedButtons);
    }

    [Fact]
    public void Inconsistent_down_or_up_throws()
    {
        Assert.Throws<InvalidOperationException>(() => new InputSequenceBuilder().Up());
        Assert.Throws<InvalidOperationException>(() => new InputSequenceBuilder().Down().Down());
    }

    [Fact]
    public void AppendRaw_allows_inconsistent_sequences_without_changing_state()
    {
        var orphanUp = InputEvent.ButtonUp(new MonotonicTimestamp(-5), new ScreenPoint(1, 1), MouseButton.Left, PressedButtons.None);

        var builder = new InputSequenceBuilder().AppendRaw(orphanUp);

        Assert.Equal(orphanUp, Assert.Single(builder.Build()));
        Assert.Equal(MonotonicTimestamp.Zero, builder.Now);
        Assert.Equal(PressedButtons.None, builder.Pressed);
    }

    [Fact]
    public void Build_returns_snapshot()
    {
        var builder = new InputSequenceBuilder().Click();
        var snapshot = builder.Build();

        builder.Click();

        Assert.Equal(2, snapshot.Count);
        Assert.Equal(4, builder.Events.Count);
    }

    [Fact]
    public void Negative_wait_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new InputSequenceBuilder().Wait(-1));
    }
}
