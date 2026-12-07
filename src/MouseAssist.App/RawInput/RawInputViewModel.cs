using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MouseAssist.App.Infrastructure;
using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.RawInput;
using MouseAssist.Windows.RawInput;

namespace MouseAssist.App.RawInput;

/// <summary>
/// Maus-Diagnose per Raw Input (A02): misst auf ausdrücklichen Klick eine feste Zeit lang die Meldungen der Maus
/// (Melderate, Gleichmäßigkeit, Tastenprellen) und meldet sich danach wieder ab. Kein Hook, keine Speicherung.
/// </summary>
internal sealed class RawInputViewModel : ObservableObject
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(10);

    private const int MaxSamples = 200_000;

    private readonly TimeProvider _time;
    private readonly List<RawMouseSample> _samples = [];
    private readonly Dictionary<nint, DeviceId> _devices = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private HwndSource? _source;
    private MonotonicTimestamp _start;
    private string _status = "Bereit. Während der Messung die Maus gleichmäßig im Kreis bewegen und einige Male normal klicken.";
    private IReadOnlyList<string> _results = [];
    private bool _isMeasuring;

    public RawInputViewModel(TimeProvider time)
    {
        _time = time;
        MeasureCommand = new RelayCommand(Start, () => !_isMeasuring);
        _timer.Tick += (_, _) => OnTick();
    }

    public RelayCommand MeasureCommand { get; }

    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public IReadOnlyList<string> Results { get => _results; private set => SetProperty(ref _results, value); }

    private void Start()
    {
        var window = Application.Current.MainWindow;
        var handle = window is null ? 0 : new WindowInteropHelper(window).Handle;
        _source = handle == 0 ? null : HwndSource.FromHwnd(handle);
        if (_source is null || !RawMouseInput.Register(handle))
        {
            _source = null;
            Status = "Raw Input konnte nicht eingerichtet werden.";
            return;
        }

        _samples.Clear();
        _devices.Clear();
        Results = [];
        _source.AddHook(WndProc);
        _start = MonotonicTimestamp.Now(_time);
        _isMeasuring = true;
        MeasureCommand.RaiseCanExecuteChanged();
        _timer.Start();
        OnTick();
    }

    private void OnTick()
    {
        var left = Duration - (MonotonicTimestamp.Now(_time) - _start);
        if (left > TimeSpan.Zero && _samples.Count < MaxSamples)
        {
            Status = string.Format(CultureInfo.CurrentCulture, "Messung läuft – noch {0:0} s. Maus im Kreis bewegen, ein paar Mal klicken.", Math.Ceiling(left.TotalSeconds));
            return;
        }

        Stop();
    }

    private void Stop()
    {
        _timer.Stop();
        RawMouseInput.Unregister();
        _source?.RemoveHook(WndProc);
        _source = null;
        _isMeasuring = false;
        MeasureCommand.RaiseCanExecuteChanged();
        Results = RawInputAnalysis.Describe(RawInputAnalysis.Compute(_samples));
        Status = string.Format(CultureInfo.CurrentCulture, "Fertig ({0} Meldungen). Die Daten werden nicht gespeichert.", _samples.Count);
        _samples.Clear();
    }

    private nint WndProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == RawMouseInput.InputMessage && _isMeasuring && _samples.Count < MaxSamples && RawMouseInput.TryRead(lParam, out var report))
        {
            DeviceId? device = null;
            if (report.Device != 0 && !_devices.TryGetValue(report.Device, out var known))
            {
                known = new DeviceId(string.Format(CultureInfo.InvariantCulture, "raw-{0}", _devices.Count + 1));
                _devices[report.Device] = known;
                device = known;
            }
            else if (report.Device != 0)
            {
                device = _devices[report.Device];
            }

            // Absolute Geräte (Tablet, Fernwartung) liefern Positionen statt Zählimpulse.
            var (dx, dy) = report.Absolute ? (0, 0) : (report.Dx, report.Dy);
            _samples.Add(new RawMouseSample(MonotonicTimestamp.Now(_time), device, dx, dy, (RawButtons)report.ButtonFlags));
        }

        return 0;
    }
}
