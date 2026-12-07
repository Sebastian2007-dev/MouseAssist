using System.Runtime.InteropServices;

namespace MouseAssist.Windows.Interop;

internal static partial class NativeMethods
{
    internal const int SM_CXDOUBLECLK = 36;
    internal const int SM_CYDOUBLECLK = 37;
    internal const int SM_CXDRAG = 68;
    internal const int SM_CYDRAG = 69;
    internal const int SM_SWAPBUTTON = 23;
    internal const int SM_XVIRTUALSCREEN = 76;
    internal const int SM_YVIRTUALSCREEN = 77;
    internal const int SM_CXVIRTUALSCREEN = 78;
    internal const int SM_CYVIRTUALSCREEN = 79;
    internal const int SM_CMONITORS = 80;

    internal const uint SPI_GETMOUSE = 0x0003;
    internal const uint SPI_GETMOUSESPEED = 0x0070;
    internal const uint SPI_SETMOUSE = 0x0004;
    internal const uint SPI_SETDOUBLECLKWIDTH = 0x001D;
    internal const uint SPI_SETDOUBLECLKHEIGHT = 0x001E;
    internal const uint SPI_SETDOUBLECLICKTIME = 0x0020;
    internal const uint SPI_SETDRAGWIDTH = 0x004C;
    internal const uint SPI_SETDRAGHEIGHT = 0x004D;
    internal const uint SPI_SETMOUSESPEED = 0x0071;

    /// <summary>Dauerhaft im Benutzerprofil speichern und Änderung an alle Fenster melden.</summary>
    internal const uint SPIF_UPDATEINIFILE_SENDCHANGE = 0x0001 | 0x0002;

    [LibraryImport("user32.dll")]
    internal static partial uint GetDpiForSystem();

    [LibraryImport("user32.dll")]
    internal static partial uint GetDoubleClickTime();

    [LibraryImport("user32.dll")]
    internal static partial int GetSystemMetrics(int nIndex);

    /// <summary>SPI_GET*: <paramref name="pvParam"/> zeigt auf den Ergebnispuffer. SPI_SET*: Wert je nach Aktion in uiParam oder pvParam.</summary>
    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool SystemParametersInfo(uint uiAction, uint uiParam, void* pvParam, uint fWinIni);
}
