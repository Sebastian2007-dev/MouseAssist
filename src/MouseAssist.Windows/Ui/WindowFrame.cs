using System.Runtime.InteropServices;

namespace MouseAssist.Windows.Ui;

/// <summary>Fensterrahmen an hell/dunkel anpassen (Windows 10 20H1+ / Windows 11); auf älteren Systemen ohne Wirkung.</summary>
public static partial class WindowFrame
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    public static void SetDarkTitleBar(nint hwnd, bool dark)
    {
        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
