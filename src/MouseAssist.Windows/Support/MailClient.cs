using System.Runtime.InteropServices;
using static MouseAssist.Windows.Interop.MapiNativeMethods;

namespace MouseAssist.Windows.Support;

public enum MailResult
{
    /// <summary>Mailprogramm hat die Mail übernommen (gesendet oder als Entwurf).</summary>
    Sent,

    /// <summary>Im Mailprogramm abgebrochen.</summary>
    Cancelled,

    /// <summary>Kein MAPI-fähiges Mailprogramm (z. B. nur Webmail oder neues Outlook).</summary>
    Unavailable,
}

/// <summary>
/// Öffnet das Standard-Mailprogramm mit Empfänger, Betreff, Text und Anhang (Simple MAPI, V01). Gesendet wird nur
/// vom Nutzer im Mailprogramm. Blockiert, bis das Mailprogramm zurückkehrt: nicht im UI-Thread aufrufen.
/// </summary>
public static class MailClient
{
    public static MailResult Compose(string to, string subject, string body, string? attachmentPath)
    {
        ArgumentNullException.ThrowIfNull(to);
        var allocated = new List<nint>();
        nint Str(string s)
        {
            var p = Marshal.StringToHGlobalUni(s);
            allocated.Add(p);
            return p;
        }

        nint Block(int size)
        {
            var p = Marshal.AllocHGlobal(size);
            allocated.Add(p);
            return p;
        }

        try
        {
            var recip = new MapiRecipDescW { RecipClass = MAPI_TO, Name = Str(to), Address = Str("SMTP:" + to) };
            var recipPtr = Block(Marshal.SizeOf<MapiRecipDescW>());
            Marshal.StructureToPtr(recip, recipPtr, false);

            var message = new MapiMessageW
            {
                Subject = Str(subject),
                NoteText = Str(body),
                RecipCount = 1,
                Recips = recipPtr,
            };

            if (attachmentPath is not null && File.Exists(attachmentPath))
            {
                var file = new MapiFileDescW { Position = uint.MaxValue, PathName = Str(attachmentPath), FileName = Str(Path.GetFileName(attachmentPath)) };
                var filePtr = Block(Marshal.SizeOf<MapiFileDescW>());
                Marshal.StructureToPtr(file, filePtr, false);
                message.FileCount = 1;
                message.Files = filePtr;
            }

            var result = MAPISendMailW(0, 0, ref message, MAPI_DIALOG | MAPI_LOGON_UI, 0);
            return result switch
            {
                SUCCESS_SUCCESS => MailResult.Sent,
                MAPI_USER_ABORT => MailResult.Cancelled,
                _ => MailResult.Unavailable,
            };
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or SEHException)
        {
            return MailResult.Unavailable;
        }
        finally
        {
            foreach (var p in allocated)
            {
                Marshal.FreeHGlobal(p);
            }
        }
    }
}
