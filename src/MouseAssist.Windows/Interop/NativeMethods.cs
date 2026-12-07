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

    [LibraryImport("user32.dll")]
    internal static partial uint GetDoubleClickTime();

    [LibraryImport("user32.dll")]
    internal static partial int GetSystemMetrics(int nIndex);

    /// <summary>Nur für SPI_GET*-Abfragen verwenden; <paramref name="pvParam"/> zeigt auf den Ergebnispuffer.</summary>
    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool SystemParametersInfo(uint uiAction, uint uiParam, void* pvParam, uint fWinIni);
}
