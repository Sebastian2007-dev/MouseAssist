using System.Diagnostics;
using System.Runtime.InteropServices;
using MouseAssist.Core.Assist;
using MouseAssist.Core.Gestures;
using MouseAssist.Core.Input;
using MouseAssist.Windows.Interop;
using static MouseAssist.Windows.Interop.HookNativeMethods;

namespace MouseAssist.Windows.Assist;

/// <summary>
/// Globaler Low-Level-Maus-Hook des Hintergrunddienstes. Klickstabilisierung (A03): kleine Bewegungen kurz nach
/// Down/Up werden verworfen. Sonst werden physische Bewegungen verworfen und als absolute, markierte Bewegung zum
/// geformten Ziel neu eingespeist (absolut, damit die Windows-Beschleunigung nicht doppelt wirkt); ohne Formung gehen
/// sie unverändert durch. Tasten, Rad, fremde und eigene injizierte Ereignisse gehen unverändert durch. Fail-open: jede Ausnahme oder
/// wiederholt langsame Verarbeitung schaltet die Anpassung ab. Installieren und Ereignisse laufen auf dem Thread mit
/// der Nachrichtenschleife.
/// </summary>
public sealed unsafe class AssistHook : IDisposable
{
    /// <summary>Kennung eigener Eingaben in dwExtraInfo („MASS“), verhindert Rekursion.</summary>
    public const nuint InjectionMarker = 0x4D415353;

    /// <summary>Ab dieser Dauer gilt ein Aufruf als langsam (Ziel P99 &lt; 1 ms).</summary>
    public static readonly TimeSpan SlowCall = TimeSpan.FromMilliseconds(5);

    public const int MaxSlowCalls = 10;

    /// <summary>
    /// Nur so viele langsame Aufrufe innerhalb dieses Fensters schalten ab (anhaltende Überlast); vereinzelte Ausreißer
    /// über Stunden (Start, kurze Last) nicht.
    /// </summary>
    public static readonly TimeSpan SlowWindow = TimeSpan.FromSeconds(10);

    /// <summary>
    /// So viele eigene Bewegungen ohne Rückmeldung gelten als blockiert (UIPI: Fenster mit höheren Rechten im
    /// Vordergrund). Dann wird <see cref="BlockedBypassMs"/> lang unverändert durchgereicht, damit der Zeiger nie hängt.
    /// </summary>
    public const int MaxPendingInjections = 8;

    public const uint BlockedBypassMs = 1000;

    private delegate nint HookProc(int nCode, nint wParam, nint lParam);

    private readonly HookProc _proc;
    private readonly bool _shapeForeignInjected;
    private nint _hook;
    private readonly ClickStabilizer _clicks = new();
    private PointerShaper? _shaper;
    private volatile bool _active;
    private volatile bool _paused;
    private volatile bool _failed;
    private int _pendingInjections;
    private POINT _pendingTarget;
    private int _slowCalls;
    private long _slowWindowStart;
    private uint? _bypassUntil;

    /// <param name="shapeForeignInjected">Nur für automatische Prüfungen: auch fremde injizierte Bewegungen formen.</param>
    public AssistHook(bool shapeForeignInjected = false)
    {
        _proc = Callback;
        _shapeForeignInjected = shapeForeignInjected;
    }

    public bool IsPaused { get => _paused; set => _paused = value; }

    /// <summary>Abgeschaltet nach Fehler oder Überlast; ein neues Profil setzt das zurück.</summary>
    public bool HasFailed => _failed;

    public string? FailureReason { get; private set; }

    /// <summary>Wie oft eigene Eingaben blockiert waren und kurz durchgereicht wurde (Diagnose).</summary>
    public int BlockedEpisodes { get; private set; }

    public bool IsActive => _active && !_paused && !_failed;

    /// <summary>Verworfene Bewegungen der Klickstabilisierung (Diagnose).</summary>
    public long SuppressedMoves => _clicks.SuppressedMoves;

    /// <summary>Profil wechseln (beliebiger Thread). Inaktive oder ungültige Profile schalten die Anpassung aus.</summary>
    public void SetProfile(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var active = profile.IsActive;
        var shapes = active && profile.ShapesMovement;
        Volatile.Write(ref _shaper, shapes ? new PointerShaper(profile) : null);
        _clicks.Request(active && profile.Click is { } click ? click.ToOptions() : ClickStabilizationOptions.Off);
        _active = active;
        _slowCalls = 0;
        FailureReason = null;
        _failed = false;
    }

    public void Install()
    {
        if (_hook != 0)
        {
            return;
        }

        _hook = SetWindowsHookEx(WH_MOUSE_LL, Marshal.GetFunctionPointerForDelegate(_proc), GetModuleHandle(0), 0);
        if (_hook == 0)
        {
            throw new InvalidOperationException($"Maus-Hook konnte nicht installiert werden (Fehler {Marshal.GetLastPInvokeError()}).");
        }
    }

    public void Dispose()
    {
        if (_hook != 0)
        {
            UnhookWindowsHookEx(_hook);
            _hook = 0;
        }
    }

    private nint Callback(int nCode, nint wParam, nint lParam)
    {
        if (nCode != HC_ACTION)
        {
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        bool swallow;
        var start = Stopwatch.GetTimestamp();
        try
        {
            swallow = Handle(wParam, (MSLLHOOKSTRUCT*)lParam);
        }
        catch (Exception ex)
        {
            // Fail-open: nichts mehr anpassen, dieses Ereignis normal weitergeben.
            _failed = true;
            FailureReason = ex.GetType().Name;
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        // Gemessen wird nur die eigene Entscheidung, nicht nachfolgende fremde Hooks.
        CountIfSlow(start);
        return swallow ? 1 : CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void CountIfSlow(long start)
    {
        var now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(start, now) <= SlowCall)
        {
            return;
        }

        if (_slowCalls == 0 || Stopwatch.GetElapsedTime(_slowWindowStart, now) > SlowWindow)
        {
            _slowWindowStart = now;
            _slowCalls = 0;
        }

        if (++_slowCalls >= MaxSlowCalls && !_failed)
        {
            _failed = true;
            FailureReason = "zu langsame Verarbeitung";
        }
    }

    /// <returns>true = Ereignis verwerfen.</returns>
    private bool Handle(nint message, MSLLHOOKSTRUCT* info)
    {
        if ((info->Flags & LLMHF_INJECTED) != 0)
        {
            if (info->ExtraInfo == InjectionMarker)
            {
                if (_pendingInjections > 0)
                {
                    _pendingInjections--;
                }

                return false;
            }

            if (!_shapeForeignInjected)
            {
                // Fremde Tastenereignisse zählen für den Tastenstatus, ihre Bewegungen bleiben unberührt.
                TrackButton(message, info);
                return false;
            }
        }

        if (TrackButton(message, info) || message != WM_MOUSEMOVE)
        {
            return false;
        }

        if (!_active || _paused || _failed)
        {
            _clicks.Reset();
            return false;
        }

        if (_clicks.ShouldSuppressMove(info->Pt.X, info->Pt.Y, info->Time))
        {
            return true;
        }

        var shaper = Volatile.Read(ref _shaper);
        if (shaper is null || !GetCursorPos(out var cursor))
        {
            return false;
        }

        if (_bypassUntil is { } until)
        {
            if (unchecked((int)(info->Time - until)) < 0)
            {
                return false;
            }

            _bypassUntil = null;
        }

        if (_pendingInjections >= MaxPendingInjections)
        {
            // Eigene Eingaben kommen nicht an: durchreichen statt den Zeiger festzuhalten.
            _pendingInjections = 0;
            _bypassUntil = info->Time + BlockedBypassMs;
            BlockedEpisodes++;
            return false;
        }

        // info->Pt = Zeiger + Bewegung nach Windows-Beschleunigung; Bezug ist der Zeiger vor dieser Bewegung.
        var dx = info->Pt.X - cursor.X;
        var dy = info->Pt.Y - cursor.Y;
        var (ox, oy) = shaper.Shape(dx, dy, info->Time);
        var origin = _pendingInjections > 0 ? _pendingTarget : cursor;
        if (ox == 0 && oy == 0)
        {
            return true;
        }

        var target = Clamp(origin.X + ox, origin.Y + oy);
        Inject(target);
        return true;
    }

    /// <returns>true, wenn es ein Tastenereignis war (wird immer durchgereicht).</returns>
    private bool TrackButton(nint message, MSLLHOOKSTRUCT* info)
    {
        var (button, down) = (int)message switch
        {
            WM_LBUTTONDOWN => (MouseButton.Left, true),
            WM_LBUTTONUP => (MouseButton.Left, false),
            WM_RBUTTONDOWN => (MouseButton.Right, true),
            WM_RBUTTONUP => (MouseButton.Right, false),
            WM_MBUTTONDOWN => (MouseButton.Middle, true),
            WM_MBUTTONUP => (MouseButton.Middle, false),
            WM_XBUTTONDOWN or WM_XBUTTONUP => ((info->MouseData >> 16) == 2 ? MouseButton.XButton2 : MouseButton.XButton1, (int)message == WM_XBUTTONDOWN),
            _ => (MouseButton.None, false),
        };
        if (button == MouseButton.None)
        {
            return false;
        }

        _clicks.Button(button, down, info->Pt.X, info->Pt.Y, info->Time);
        return true;
    }

    private void Inject(POINT target)
    {
        var vx = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        var vy = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        var vw = Math.Max(2, NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN));
        var vh = Math.Max(2, NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN));
        var input = new INPUT
        {
            Type = INPUT_MOUSE,
            Mouse = new MOUSEINPUT
            {
                Dx = (int)Math.Round((target.X - vx) * 65535.0 / (vw - 1)),
                Dy = (int)Math.Round((target.Y - vy) * 65535.0 / (vh - 1)),
                Flags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK,
                ExtraInfo = InjectionMarker,
            },
        };

        if (SendInput(1, &input, sizeof(INPUT)) == 1)
        {
            _pendingInjections++;
            _pendingTarget = target;
        }
    }

    private static POINT Clamp(int x, int y)
    {
        var vx = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        var vy = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        var vw = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
        var vh = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);
        return new POINT { X = Math.Clamp(x, vx, vx + vw - 1), Y = Math.Clamp(y, vy, vy + vh - 1) };
    }
}
