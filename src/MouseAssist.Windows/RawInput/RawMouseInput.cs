using System.Runtime.InteropServices;

namespace MouseAssist.Windows.RawInput;

/// <summary>Eine gelesene Raw-Input-Mausmeldung.</summary>
/// <param name="Device">Gerätehandle; 0 = eingespeist (SendInput).</param>
/// <param name="ButtonFlags">RI_MOUSE_*-Bits.</param>
public readonly record struct RawMouseReport(nint Device, int Dx, int Dy, bool Absolute, ushort ButtonFlags);

/// <summary>
/// Raw Input für die Diagnose (A02): Registrierung für ein Fenster (auch im Hintergrund, RIDEV_INPUTSINK) und Lesen
/// von WM_INPUT. Kein Hook, verändert keine Eingaben; nur während einer ausdrücklich gestarteten Messung registrieren.
/// </summary>
public static unsafe partial class RawMouseInput
{
    /// <summary>WM_INPUT.</summary>
    public const int InputMessage = 0x00FF;

    private const uint RIDEV_REMOVE = 0x1;
    private const uint RIDEV_INPUTSINK = 0x100;
    private const uint RID_INPUT = 0x10000003;
    private const uint RIM_TYPEMOUSE = 0;
    private const ushort MOUSE_MOVE_ABSOLUTE = 0x1;

    public static bool Register(nint window) => Set(window, RIDEV_INPUTSINK);

    public static bool Unregister() => Set(0, RIDEV_REMOVE);

    /// <param name="lParam">lParam von WM_INPUT.</param>
    public static bool TryRead(nint lParam, out RawMouseReport report)
    {
        report = default;
        var headerSize = (uint)sizeof(RAWINPUTHEADER);
        var buffer = stackalloc byte[128];
        var size = 128u;
        if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, headerSize) == uint.MaxValue || size < headerSize + 24)
        {
            return false;
        }

        var header = (RAWINPUTHEADER*)buffer;
        if (header->Type != RIM_TYPEMOUSE)
        {
            return false;
        }

        var mouse = buffer + headerSize;
        var flags = *(ushort*)mouse;
        report = new RawMouseReport(
            header->Device,
            *(int*)(mouse + 12),
            *(int*)(mouse + 16),
            (flags & MOUSE_MOVE_ABSOLUTE) != 0,
            *(ushort*)(mouse + 4));
        return true;
    }

    private static bool Set(nint window, uint flags)
    {
        var device = new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x02, Flags = flags, Target = window };
        return RegisterRawInputDevices(&device, 1, (uint)sizeof(RAWINPUTDEVICE));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint Type;
        public uint Size;
        public nint Device;
        public nint WParam;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterRawInputDevices(RAWINPUTDEVICE* devices, uint count, uint size);

    [LibraryImport("user32.dll")]
    private static partial uint GetRawInputData(nint rawInput, uint command, void* data, ref uint size, uint headerSize);
}
