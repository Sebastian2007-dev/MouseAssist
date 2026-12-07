using MouseAssist.Core.Input;
using MouseAssist.Windows.Interop;

namespace MouseAssist.Windows.Settings;

/// <summary>
/// Liest die aktuellen Windows-Schwellen für Doppelklick und Drag (nur lesend, ändert nichts).
/// GetSystemMetrics liefert Werte für die DPI des Prozesses bzw. des Systems; bei gemischt skalierten
/// Monitoren können die Pixelwerte je Monitor abweichen.
/// </summary>
public static class SystemGestureThresholds
{
    public static GestureThresholds Read()
    {
        var doubleClickMs = NativeMethods.GetDoubleClickTime();
        return new GestureThresholds(
            TimeSpan.FromMilliseconds(doubleClickMs == 0 ? 500 : doubleClickMs),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDOUBLECLK),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDOUBLECLK),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDRAG),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDRAG));
    }
}
