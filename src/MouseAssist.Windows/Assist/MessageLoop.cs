using static MouseAssist.Windows.Interop.HookNativeMethods;

namespace MouseAssist.Windows.Assist;

/// <summary>Nachrichtenschleife ohne Fenster für Hook und globalen Hotkey (Hintergrunddienst).</summary>
public sealed class MessageLoop
{
    private const int HotkeyId = 1;

    public uint ThreadId { get; } = GetCurrentThreadId();

    /// <summary>Notaus/Pause: Strg+Alt+Umschalt+M. false, wenn schon belegt.</summary>
    public static bool RegisterEmergencyHotkey() =>
        RegisterHotKey(0, HotkeyId, MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT, 'M');

    public static void UnregisterEmergencyHotkey() => UnregisterHotKey(0, HotkeyId);

    /// <summary>Kurzer Ton als Rückmeldung ohne Fenster.</summary>
    public static void Beep(bool warning) => MessageBeep(warning ? MB_ICONHAND : MB_OK);

    /// <summary>Läuft auf dem aufrufenden Thread, bis <see cref="Quit"/> aufgerufen wird.</summary>
    public void Run(Action onHotkey)
    {
        ArgumentNullException.ThrowIfNull(onHotkey);
        if (GetCurrentThreadId() != ThreadId)
        {
            throw new InvalidOperationException("Die Schleife muss auf dem Thread laufen, der sie erzeugt hat.");
        }

        while (GetMessage(out var msg, 0, 0, 0) > 0)
        {
            if (msg.Message == WM_HOTKEY && msg.WParam == HotkeyId)
            {
                onHotkey();
            }
        }
    }

    /// <summary>Beendet <see cref="Run"/> von einem anderen Thread aus.</summary>
    public void Quit() => PostThreadMessage(ThreadId, WM_QUIT, 0, 0);
}
