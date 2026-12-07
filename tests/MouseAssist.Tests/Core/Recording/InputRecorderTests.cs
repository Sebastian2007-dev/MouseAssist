using MouseAssist.Core.Input;
using MouseAssist.Core.Recording;
using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Core.Recording;

public class InputRecorderTests
{
    private static readonly ScreenPoint P = new(5, 5);
    private const InputOrigin Origin = InputOrigin.Unknown;

    private static MonotonicTimestamp Ms(int ms) => MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(ms));

    [Fact]
    public void Does_not_record_before_start()
    {
        var recorder = new InputRecorder();

        Assert.False(recorder.IsRecording);
        Assert.False(recorder.RecordMove(Ms(0), P, Origin));
        Assert.False(recorder.RecordButtonDown(Ms(0), P, MouseButton.Left, Origin));
        Assert.Equal(0, recorder.Count);
    }

    [Fact]
    public void Records_click_with_consistent_state()
    {
        var recorder = new InputRecorder();
        recorder.Start();

        recorder.RecordButtonDown(Ms(0), P, MouseButton.Left, Origin);
        recorder.RecordMove(Ms(10), P.Offset(1, 0), Origin);
        recorder.RecordButtonUp(Ms(90), P.Offset(1, 0), MouseButton.Left, Origin);

        var events = recorder.Snapshot();
        Assert.Equal([InputEventKind.ButtonDown, InputEventKind.Move, InputEventKind.ButtonUp], events.Select(e => e.Kind));
        Assert.Equal(PressedButtons.Left, events[1].PressedButtons);
        Assert.Equal(PressedButtons.None, events[2].PressedButtons);
        Assert.All(events, e => Assert.Equal(InputOrigin.Unknown, e.Origin));
        Assert.Equal(events[^1], recorder.LastEvent);
    }

    [Fact]
    public void LastEvent_is_null_when_empty()
    {
        Assert.Null(new InputRecorder().LastEvent);
    }

    [Fact]
    public void Stop_ends_recording_but_keeps_events()
    {
        var recorder = new InputRecorder();
        recorder.Start();
        recorder.RecordMove(Ms(0), P, Origin);

        recorder.Stop();

        Assert.False(recorder.RecordMove(Ms(1), P, Origin));
        Assert.Single(recorder.Snapshot());
    }

    [Fact]
    public void Up_for_button_pressed_before_start_is_discarded_and_counted()
    {
        var recorder = new InputRecorder();
        recorder.Start();

        Assert.False(recorder.RecordButtonUp(Ms(0), P, MouseButton.Left, Origin));

        Assert.Equal(0, recorder.Count);
        Assert.Equal(1, recorder.DiscardedInconsistentCount);
    }

    [Fact]
    public void Duplicate_down_is_discarded_and_counted()
    {
        var recorder = new InputRecorder();
        recorder.Start();
        recorder.RecordButtonDown(Ms(0), P, MouseButton.Left, Origin);

        Assert.False(recorder.RecordButtonDown(Ms(5), P, MouseButton.Left, Origin));

        Assert.Equal(1, recorder.Count);
        Assert.Equal(1, recorder.DiscardedInconsistentCount);
    }

    [Fact]
    public void Restart_resets_button_state()
    {
        var recorder = new InputRecorder();
        recorder.Start();
        recorder.RecordButtonDown(Ms(0), P, MouseButton.Left, Origin);
        recorder.Stop();

        recorder.Start();

        Assert.Equal(PressedButtons.None, recorder.Pressed);
        Assert.True(recorder.RecordButtonDown(Ms(10), P, MouseButton.Left, Origin));
    }

    [Fact]
    public void InterruptGesture_resets_pressed_buttons_and_counts()
    {
        var recorder = new InputRecorder();
        recorder.Start();
        recorder.RecordButtonDown(Ms(0), P, MouseButton.Left, Origin);

        recorder.InterruptGesture();
        recorder.InterruptGesture(); // ohne gedrückte Taste wirkungslos

        Assert.Equal(1, recorder.InterruptedGestureCount);
        Assert.Equal(PressedButtons.None, recorder.Pressed);
        Assert.True(recorder.RecordButtonDown(Ms(20), P, MouseButton.Left, Origin));
    }

    [Fact]
    public void Recording_stops_when_capacity_is_reached()
    {
        var recorder = new InputRecorder(capacity: 2);
        recorder.Start();

        Assert.True(recorder.RecordMove(Ms(0), P, Origin));
        Assert.True(recorder.RecordMove(Ms(1), P, Origin));
        Assert.False(recorder.RecordMove(Ms(2), P, Origin));

        Assert.Equal(2, recorder.Count);
        Assert.True(recorder.CapacityReached);
        Assert.False(recorder.IsRecording);
    }

    [Fact]
    public void Start_when_full_does_not_record_until_cleared()
    {
        var recorder = new InputRecorder(capacity: 1);
        recorder.Start();
        recorder.RecordMove(Ms(0), P, Origin);

        recorder.Start();
        Assert.False(recorder.IsRecording);

        recorder.Clear();
        recorder.Start();
        Assert.True(recorder.IsRecording);
        Assert.False(recorder.CapacityReached);
    }

    [Fact]
    public void Clear_resets_events_and_counters()
    {
        var recorder = new InputRecorder();
        recorder.Start();
        recorder.RecordButtonUp(Ms(0), P, MouseButton.Left, Origin);
        recorder.RecordMove(Ms(1), P, Origin);

        recorder.Clear();

        Assert.Equal(0, recorder.Count);
        Assert.Equal(0, recorder.DiscardedInconsistentCount);
        Assert.True(recorder.IsRecording);
    }

    [Fact]
    public void Zero_wheel_delta_is_ignored()
    {
        var recorder = new InputRecorder();
        recorder.Start();

        Assert.False(recorder.RecordWheel(Ms(0), P, 0, horizontal: false, Origin));
        Assert.True(recorder.RecordWheel(Ms(0), P, -120, horizontal: false, Origin));
    }

    [Fact]
    public void Concurrent_recording_keeps_all_events()
    {
        var recorder = new InputRecorder();
        recorder.Start();

        Parallel.For(0, 1_000, i => recorder.RecordMove(Ms(i), P, Origin));

        Assert.Equal(1_000, recorder.Count);
    }
}
