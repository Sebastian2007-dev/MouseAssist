using System.Runtime.InteropServices;

namespace MouseAssist.Windows.Interop;

/// <summary>Simple MAPI (Unicode): Mail im Standard-Mailprogramm mit Anhang vorbereiten.</summary>
internal static partial class MapiNativeMethods
{
    internal const uint MAPI_LOGON_UI = 0x1;
    internal const uint MAPI_DIALOG = 0x8;
    internal const uint MAPI_TO = 1;
    internal const uint SUCCESS_SUCCESS = 0;
    internal const uint MAPI_USER_ABORT = 1;

    [LibraryImport("mapi32.dll")]
    internal static partial uint MAPISendMailW(nint session, nint uiParam, ref MapiMessageW message, uint flags, uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MapiMessageW
    {
        public uint Reserved;
        public nint Subject;
        public nint NoteText;
        public nint MessageType;
        public nint DateReceived;
        public nint ConversationId;
        public uint Flags;
        public nint Originator;
        public uint RecipCount;
        public nint Recips;
        public uint FileCount;
        public nint Files;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MapiRecipDescW
    {
        public uint Reserved;
        public uint RecipClass;
        public nint Name;
        public nint Address;
        public uint EntryIdSize;
        public nint EntryId;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MapiFileDescW
    {
        public uint Reserved;
        public uint Flags;
        public uint Position;
        public nint PathName;
        public nint FileName;
        public nint FileType;
    }
}
