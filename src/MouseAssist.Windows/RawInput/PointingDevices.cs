using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace MouseAssist.Windows.RawInput;

/// <summary>
/// Angeschlossene Zeigegeräte (P04) als kurze Hashes ihrer Raw-Input-Gerätenamen: erkennt einen Mauswechsel, ohne
/// Gerätenamen zu speichern. Leere Liste, wenn Windows nichts liefert.
/// </summary>
public static unsafe partial class PointingDevices
{
    private const uint RIM_TYPEMOUSE = 0;
    private const uint RIDI_DEVICENAME = 0x20000007;

    public static IReadOnlyList<string> Hashes()
    {
        var count = 0u;
        var entrySize = (uint)sizeof(RAWINPUTDEVICELIST);
        if (GetRawInputDeviceList(null, ref count, entrySize) == uint.MaxValue || count == 0)
        {
            return [];
        }

        var list = new RAWINPUTDEVICELIST[count];
        fixed (RAWINPUTDEVICELIST* p = list)
        {
            var got = GetRawInputDeviceList(p, ref count, entrySize);
            if (got == uint.MaxValue)
            {
                return [];
            }

            count = got;
        }

        var result = new SortedSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            if (list[i].Type == RIM_TYPEMOUSE && Name(list[i].Device) is { Length: > 0 } name)
            {
                var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name.ToUpperInvariant()));
                result.Add(Convert.ToHexString(hash, 0, 6));
            }
        }

        return [.. result];
    }

    private static string? Name(nint device)
    {
        var chars = 0u;
        if (GetRawInputDeviceInfoW(device, RIDI_DEVICENAME, null, ref chars) != 0 || chars == 0 || chars > 1024)
        {
            return null;
        }

        var buffer = stackalloc char[(int)chars];
        var got = GetRawInputDeviceInfoW(device, RIDI_DEVICENAME, buffer, ref chars);
        return got is 0 or uint.MaxValue ? null : new string(buffer, 0, (int)Math.Min(got, chars)).TrimEnd('\0');
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICELIST
    {
        public nint Device;
        public uint Type;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint GetRawInputDeviceList(RAWINPUTDEVICELIST* list, ref uint count, uint size);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint GetRawInputDeviceInfoW(nint device, uint command, void* data, ref uint size);
}
