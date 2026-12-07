using System.Text;

namespace MouseAssist.Storage.Support;

/// <summary>
/// Verschleierung der Empfängeradresse (V01). Die Adresse steht nie im Quellcode; das Installer-Skript setzt sie
/// verschleiert als Assembly-Metadatum „SupportToken“ ein. Schützt nur vor einfachem Auslesen (Textsuche in der EXE),
/// nicht vor gezielter Analyse.
/// </summary>
public static class SupportAddress
{
    private static readonly byte[] Key = [0x5A, 0x13, 0xC7, 0x2E, 0x91, 0x4B, 0xE8, 0x06, 0x7D, 0xB2, 0x39, 0xF4, 0x60, 0x0D, 0xA5, 0x88];

    public static string Encode(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return Convert.ToBase64String(Mix(Encoding.UTF8.GetBytes(address)));
    }

    /// <returns>null, wenn kein gültiger Token.</returns>
    public static string? Decode(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var text = Encoding.UTF8.GetString(Mix(Convert.FromBase64String(token)));
            return text.Contains('@', StringComparison.Ordinal) && !text.Any(char.IsWhiteSpace) ? text : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static byte[] Mix(byte[] data)
    {
        var result = new byte[data.Length];
        for (var i = 0; i < data.Length; i++)
        {
            result[i] = (byte)(data[i] ^ Key[i % Key.Length] ^ (byte)(i * 31));
        }

        return result;
    }
}
