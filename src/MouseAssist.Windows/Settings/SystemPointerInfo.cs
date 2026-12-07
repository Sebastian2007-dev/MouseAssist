using MouseAssist.Core.Input;
using MouseAssist.Windows.Interop;

namespace MouseAssist.Windows.Settings;

/// <summary>Zeigeroptionen und Bildschirmanordnung zur Dokumentation einer Messung (nur lesend).</summary>
/// <param name="PointerSpeed">1–20, Windows-Standard 10; null, falls nicht lesbar.</param>
/// <param name="EnhancePointerPrecision">„Zeigerbeschleunigung verbessern“; null, falls nicht lesbar.</param>
/// <param name="VirtualScreen">Umschließendes Rechteck aller Monitore in physischen Pixeln (kann negativ beginnen).</param>
public sealed record SystemPointerInfo(
    int? PointerSpeed,
    bool? EnhancePointerPrecision,
    bool ButtonsSwapped,
    int MonitorCount,
    ScreenRect VirtualScreen)
{
    public static unsafe SystemPointerInfo Read()
    {
        int speed;
        int? pointerSpeed = NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSESPEED, 0, &speed, 0) ? speed : null;

        // SPI_GETMOUSE: [Schwelle1, Schwelle2, Beschleunigung]; Beschleunigung != 0 bedeutet „Zeigerbeschleunigung verbessern“.
        var mouse = stackalloc int[3];
        bool? enhance = NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSE, 0, mouse, 0) ? mouse[2] != 0 : null;

        return new SystemPointerInfo(
            pointerSpeed,
            enhance,
            NativeMethods.GetSystemMetrics(NativeMethods.SM_SWAPBUTTON) != 0,
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CMONITORS),
            new ScreenRect(
                NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN),
                NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN),
                NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN),
                NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN)));
    }
}
