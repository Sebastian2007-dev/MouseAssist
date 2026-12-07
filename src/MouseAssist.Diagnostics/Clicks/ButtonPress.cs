using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Clicks;

/// <summary>
/// Ein Tastendruck von Down bis Up mit Klickdrift (TESTKONZEPT.md, Abschnitt 3:
/// maximale Distanz zur Down-Position bis Up, nicht nur Enddistanz).
/// </summary>
public sealed record ButtonPress(
    MouseButton Button,
    MonotonicTimestamp DownTime,
    ScreenPoint DownPosition,
    MonotonicTimestamp? UpTime,
    ScreenPoint? UpPosition,
    double MaxDrift,
    bool ExceededDragArea)
{
    public bool IsReleased => UpTime.HasValue;

    public TimeSpan? HoldDuration => UpTime - DownTime;
}

public static class ButtonPressExtractor
{
    /// <summary>
    /// Zerlegt eine Ereignisfolge in Tastendrücke, sortiert nach Down-Zeitpunkt. Mehrere Tasten dürfen sich überlappen.
    /// Ein Down für eine bereits gedrückte Taste wird ignoriert; ein Up ohne Down ebenfalls.
    /// Drücke ohne Up werden mit <see cref="ButtonPress.UpTime"/> = null geliefert.
    /// </summary>
    public static IReadOnlyList<ButtonPress> Extract(IReadOnlyList<InputEvent> events, GestureThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(thresholds);

        var all = new List<PressBuilder>();
        var open = new Dictionary<MouseButton, PressBuilder>();

        foreach (var e in events)
        {
            switch (e.Kind)
            {
                case InputEventKind.ButtonDown when !open.ContainsKey(e.Button):
                    var builder = new PressBuilder(e.Button, e.Timestamp, e.Position);
                    open[e.Button] = builder;
                    all.Add(builder);
                    break;

                case InputEventKind.Move:
                    foreach (var pressed in open.Values)
                    {
                        pressed.Observe(e.Position, thresholds);
                    }

                    break;

                case InputEventKind.ButtonUp when open.Remove(e.Button, out var released):
                    released.Observe(e.Position, thresholds);
                    released.Release(e.Timestamp, e.Position);
                    break;
            }
        }

        return all.Select(b => b.ToPress()).ToArray();
    }

    private sealed class PressBuilder(MouseButton button, MonotonicTimestamp downTime, ScreenPoint downPosition)
    {
        private double _maxDrift;
        private bool _exceededDragArea;
        private MonotonicTimestamp? _upTime;
        private ScreenPoint? _upPosition;

        public void Observe(ScreenPoint position, GestureThresholds thresholds)
        {
            _maxDrift = Math.Max(_maxDrift, downPosition.DistanceTo(position));
            _exceededDragArea |= thresholds.ExceedsDragArea(downPosition, position);
        }

        public void Release(MonotonicTimestamp time, ScreenPoint position)
        {
            _upTime = time;
            _upPosition = position;
        }

        public ButtonPress ToPress() => new(button, downTime, downPosition, _upTime, _upPosition, _maxDrift, _exceededDragArea);
    }
}
