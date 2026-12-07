using System.Collections.ObjectModel;
using System.Globalization;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Input;
using MouseAssist.Core.Input;
using MouseAssist.Core.Recording;
using MouseAssist.Core.Time;

namespace MouseAssist.App.Recording;

/// <summary>
/// Steuert die lokale Aufzeichnung im Testfenster (Backlog D03). Die Ereignisse kommen ausschließlich
/// aus der Testfläche dieses Fensters; es gibt keinen globalen Hook.
/// </summary>
internal sealed class RecorderViewModel : ObservableObject, IMouseInputSink
{
    /// <summary>Anzahl der in der Liste angezeigten letzten Ereignisse; die Aufnahme selbst ist davon unabhängig.</summary>
    public const int MaxVisibleEvents = 200;

    /// <summary>WPF-Fensterereignisse enthalten keine Injektionsmarkierung, daher ist die Herkunft unbekannt.</summary>
    private const InputOrigin WindowOrigin = InputOrigin.Unknown;

    private readonly InputRecorder _recorder;
    private readonly TimeProvider _timeProvider;
    private MonotonicTimestamp? _firstEventTime;
    private string _statusText = string.Empty;

    public RecorderViewModel(TimeProvider timeProvider, InputRecorder? recorder = null)
    {
        _timeProvider = timeProvider;
        _recorder = recorder ?? new InputRecorder();
        StartCommand = new RelayCommand(Start, () => !_recorder.IsRecording);
        StopCommand = new RelayCommand(Stop, () => _recorder.IsRecording);
        ClearCommand = new RelayCommand(Clear);
        UpdateStatus();
    }

    public RelayCommand StartCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand ClearCommand { get; }

    public ObservableCollection<string> RecentEvents { get; } = [];

    public bool IsRecording => _recorder.IsRecording;

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public void OnMove(ScreenPoint position) => Handle(_recorder.RecordMove(Now(), position, WindowOrigin));

    public void OnButtonDown(MouseButton button, ScreenPoint position) =>
        Handle(_recorder.RecordButtonDown(Now(), position, button, WindowOrigin));

    public void OnButtonUp(MouseButton button, ScreenPoint position) =>
        Handle(_recorder.RecordButtonUp(Now(), position, button, WindowOrigin));

    public void OnWheel(int delta, ScreenPoint position) =>
        Handle(_recorder.RecordWheel(Now(), position, delta, horizontal: false, WindowOrigin));

    /// <summary>Mauscapture ging verloren (z. B. Fensterwechsel bei gedrückter Taste): laufende Geste als abgebrochen zählen.</summary>
    public void OnCaptureLost()
    {
        _recorder.InterruptGesture();
        UpdateStatus();
    }

    private MonotonicTimestamp Now() => MonotonicTimestamp.Now(_timeProvider);

    private void Start()
    {
        _recorder.Start();
        UpdateStatus();
    }

    private void Stop()
    {
        _recorder.Stop();
        UpdateStatus();
    }

    private void Clear()
    {
        _recorder.Clear();
        _firstEventTime = null;
        RecentEvents.Clear();
        UpdateStatus();
    }

    private void Handle(bool recorded)
    {
        if (recorded && _recorder.LastEvent is { } inputEvent)
        {
            _firstEventTime ??= inputEvent.Timestamp;
            RecentEvents.Insert(0, Format(inputEvent, inputEvent.Timestamp - _firstEventTime.Value));
            if (RecentEvents.Count > MaxVisibleEvents)
            {
                RecentEvents.RemoveAt(RecentEvents.Count - 1);
            }
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var state = _recorder.IsRecording ? "Aufnahme läuft"
            : _recorder.CapacityReached ? "Aufnahme beendet: Speichergrenze erreicht"
            : "Keine Aufnahme";

        StatusText = string.Format(
            CultureInfo.CurrentCulture,
            "{0} · {1:N0} Ereignisse · {2} verworfen · {3} abgebrochene Gesten",
            state,
            _recorder.Count,
            _recorder.DiscardedInconsistentCount,
            _recorder.InterruptedGestureCount);

        OnPropertyChanged(nameof(IsRecording));
        StartCommand.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
    }

    private static string Format(InputEvent e, TimeSpan sinceStart)
    {
        var detail = e.Kind switch
        {
            InputEventKind.ButtonDown or InputEventKind.ButtonUp => e.Button.ToString(),
            InputEventKind.VerticalWheel or InputEventKind.HorizontalWheel => e.WheelDelta.ToString(CultureInfo.CurrentCulture),
            _ => string.Empty,
        };

        return string.Format(
            CultureInfo.CurrentCulture,
            "{0,10:F1} ms  {1,-11} {2,-8} {3,-16} gedrückt: {4}",
            sinceStart.TotalMilliseconds,
            e.Kind,
            detail,
            e.Position,
            e.PressedButtons);
    }
}
