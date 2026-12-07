using System.Globalization;
using Microsoft.Win32;
using MouseAssist.Core.Settings;
using MouseAssist.Windows.Interop;

namespace MouseAssist.Windows.Settings;

/// <summary>
/// Liest und schreibt native Mauseinstellungen (SystemParametersInfo, dauerhaft im Benutzerprofil, ohne Adminrechte).
/// Bereichs- und Drag-Werte werden aus der Registry gelesen, weil GetSystemMetrics sie DPI-skaliert liefert; nur wenn
/// das nicht geht, wird aus den skalierten Werten zurückgerechnet.
/// </summary>
public sealed class NativeMouseSettings : IMouseSettingsAccess
{
    private const string MouseKey = @"Control Panel\Mouse";
    private const string DesktopKey = @"Control Panel\Desktop";

    /// <summary>Physische Pixel je Windows-Einheit bei der System-DPI (1,5 bei 150 %).</summary>
    public static double PixelsPerUnit
    {
        get
        {
            var dpi = NativeMethods.GetDpiForSystem();
            return dpi == 0 ? 1 : dpi / 96.0;
        }
    }

    public unsafe MouseSettings Read()
    {
        var info = SystemPointerInfo.Read();
        var scale = PixelsPerUnit;
        var doubleClickMs = (int)NativeMethods.GetDoubleClickTime();
        return new MouseSettings(
            doubleClickMs == 0 ? 500 : doubleClickMs,
            ReadUnits(MouseKey, "DoubleClickWidth", NativeMethods.SM_CXDOUBLECLK, scale),
            ReadUnits(MouseKey, "DoubleClickHeight", NativeMethods.SM_CYDOUBLECLK, scale),
            ReadUnits(DesktopKey, "DragWidth", NativeMethods.SM_CXDRAG, scale),
            ReadUnits(DesktopKey, "DragHeight", NativeMethods.SM_CYDRAG, scale),
            info.PointerSpeed ?? 10,
            info.EnhancePointerPrecision ?? false);
    }

    public unsafe bool Apply(MouseSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var current = Read();
        var ok = true;
        const uint flags = NativeMethods.SPIF_UPDATEINIFILE_SENDCHANGE;

        if (settings.DoubleClickTimeMs != current.DoubleClickTimeMs)
        {
            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDOUBLECLICKTIME, (uint)settings.DoubleClickTimeMs, null, flags);
        }

        if (settings.DoubleClickWidth != current.DoubleClickWidth)
        {
            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDOUBLECLKWIDTH, (uint)settings.DoubleClickWidth, null, flags);
        }

        if (settings.DoubleClickHeight != current.DoubleClickHeight)
        {
            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDOUBLECLKHEIGHT, (uint)settings.DoubleClickHeight, null, flags);
        }

        if (settings.DragWidth != current.DragWidth)
        {
            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDRAGWIDTH, (uint)settings.DragWidth, null, flags);
        }

        if (settings.DragHeight != current.DragHeight)
        {
            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDRAGHEIGHT, (uint)settings.DragHeight, null, flags);
        }

        if (settings.PointerSpeed != current.PointerSpeed)
        {
            // SPI_SETMOUSESPEED erwartet den Wert selbst in pvParam.
            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSESPEED, 0, (void*)(nint)Math.Clamp(settings.PointerSpeed, MouseSettings.MinPointerSpeed, MouseSettings.MaxPointerSpeed), flags);
        }

        if (settings.EnhancePointerPrecision != current.EnhancePointerPrecision)
        {
            // [Schwelle1, Schwelle2, Beschleunigung]; Windows-Standard mit Beschleunigung: 6, 10, 1.
            var mouse = stackalloc int[3];
            if (!NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSE, 0, mouse, 0))
            {
                return false;
            }

            if (settings.EnhancePointerPrecision)
            {
                mouse[0] = mouse[0] == 0 ? 6 : mouse[0];
                mouse[1] = mouse[1] == 0 ? 10 : mouse[1];
                mouse[2] = 1;
            }
            else
            {
                mouse[2] = 0;
            }

            ok &= NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSE, 0, mouse, flags);
        }

        return ok;
    }

    private static int ReadUnits(string key, string name, int metric, double scale)
    {
        try
        {
            using var reg = Registry.CurrentUser.OpenSubKey(key);
            if (reg?.GetValue(name) is { } value && int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var units) && units >= 0)
            {
                return units;
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
        }

        return (int)Math.Round(NativeMethods.GetSystemMetrics(metric) / scale);
    }
}
