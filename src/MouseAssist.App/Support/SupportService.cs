using System.Diagnostics;
using System.Globalization;
using System.IO;
using MouseAssist.Storage.Support;
using MouseAssist.Windows.Support;

namespace MouseAssist.App.Support;

internal enum FeedbackKind
{
    Bug,
    Idea,
    Results,
    Crash,
}

/// <summary>Erstelltes Paket: Pfad und aufgenommene Einträge.</summary>
internal sealed record SupportBundle(string Path, IReadOnlyList<string> Entries, FeedbackKind Kind);

/// <summary>
/// Rückmeldungen an den Entwickler (V01): Paket mit genau den gezeigten Daten bauen und den Versand im Mailprogramm
/// oder Webmail vorbereiten. Nichts wird automatisch verschickt; gesendet wird nur vom Nutzer.
/// </summary>
internal sealed class SupportService(CrashLog crashes, Func<string> environmentInfo, TimeProvider time)
{
    private const int KeepPackages = 5;

    private static readonly string DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MouseAssist");

    public static string? Address => AppInfo.SupportAddress;

    public bool HasNewCrash => crashes.Pending().Count > 0;

    public bool HasCrashReports => crashes.Recent(30, time.GetLocalNow()).Count > 0;

    public void DismissCrashes() => crashes.MarkSeen();

    /// <summary>Was bei „Messdaten beilegen“ mitgeht (für die Anzeige vor dem Erstellen).</summary>
    public static IReadOnlyList<string> DataDescription { get; } =
    [
        "Letzte Testergebnisse je Test und Verlauf (ohne Bewegungsrohdaten)",
        "A/B-Protokoll und individuelle Anpassung",
        "Ursprüngliche und aktuelle Windows-Mauseinstellungen",
    ];

    public SupportBundle Create(FeedbackKind kind, string text, bool includeData, bool includeCrashes)
    {
        var now = time.GetLocalNow();
        var folder = Path.Combine(DataDirectory, "rueckmeldungen");
        var path = Path.Combine(folder, string.Format(CultureInfo.InvariantCulture, "mouseassist-{0}-{1:yyyyMMdd-HHmmss}.zip", Slug(kind), now));
        var entries = new List<SupportEntry>
        {
            new("info.txt", Text: string.Join(
                Environment.NewLine,
                "MouseAssist " + AppInfo.Version,
                "Art: " + Title(kind),
                "Erstellt: " + now.ToString("O", CultureInfo.InvariantCulture),
                "Windows: " + Environment.OSVersion.VersionString,
                ".NET: " + Environment.Version,
                string.Empty,
                CrashLog.Redact(environmentInfo()))),
        };
        if (!string.IsNullOrWhiteSpace(text))
        {
            entries.Add(new("nachricht.txt", Text: text.Trim()));
        }

        if (includeData)
        {
            entries.Add(new("profil.json", FilePath: Path.Combine(DataDirectory, "profile.json")));
            entries.Add(new("ab-protokoll.jsonl", FilePath: Path.Combine(DataDirectory, "ab-log.jsonl")));
            entries.Add(new("anpassung.json", FilePath: Path.Combine(DataDirectory, "assist-profile.json")));
            entries.Add(new("dienst-status.json", FilePath: Path.Combine(DataDirectory, "agent-status.json")));
            entries.Add(new("windows-original.json", FilePath: Path.Combine(DataDirectory, "mouse-backup.json")));
        }

        if (includeCrashes)
        {
            entries.AddRange(crashes.Recent(30, now).Select(f => new SupportEntry("absturz/" + Path.GetFileName(f), FilePath: f)));
        }

        var written = SupportPackage.Create(path, entries);
        if (includeCrashes)
        {
            crashes.MarkSeen();
        }

        SupportPackage.Prune(folder, KeepPackages);
        return new SupportBundle(path, written, kind);
    }

    /// <summary>Standard-Mailprogramm mit Anhang (eigener STA-Thread, weil MAPI blockiert).</summary>
    public static Task<MailResult> ComposeInMailApp(SupportBundle bundle)
    {
        var address = Address ?? throw new InvalidOperationException("Kein Empfänger hinterlegt.");
        var done = new TaskCompletionSource<MailResult>();
        var thread = new Thread(() =>
        {
            try
            {
                done.SetResult(MailClient.Compose(address, Subject(bundle), Body(bundle, attached: true), bundle.Path));
            }
#pragma warning disable CA1031 // Fehler im fremden Mailprogramm: wie „nicht verfügbar“ behandeln.
            catch (Exception)
#pragma warning restore CA1031
            {
                done.SetResult(MailResult.Unavailable);
            }
        })
        { IsBackground = true, Name = "MouseAssist.Mail" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    public static bool OpenGmail(SupportBundle bundle) => OpenWebmail(bundle, "https://mail.google.com/mail/?view=cm&fs=1&to={0}&su={1}&body={2}");

    public static bool OpenOutlook(SupportBundle bundle) => OpenWebmail(bundle, "https://outlook.live.com/mail/0/deeplink/compose?to={0}&subject={1}&body={2}");

    /// <summary>Anderes Mailprogramm über mailto: (ohne Anhang, Datei wird im Explorer gezeigt).</summary>
    public static bool OpenMailto(SupportBundle bundle) => OpenWebmail(bundle, "mailto:{0}?subject={1}&body={2}");

    public static bool ShowInExplorer(string path) => Start("explorer.exe", "/select,\"" + path + "\"");

    public static string Title(FeedbackKind kind) => kind switch
    {
        FeedbackKind.Bug => "Fehler melden",
        FeedbackKind.Idea => "Idee oder Rückmeldung",
        FeedbackKind.Results => "Testergebnisse teilen",
        _ => "Absturzbericht",
    };

    private static bool OpenWebmail(SupportBundle bundle, string pattern)
    {
        if (Address is not { } address)
        {
            return false;
        }

        ShowInExplorer(bundle.Path);
        var url = string.Format(CultureInfo.InvariantCulture, pattern, Uri.EscapeDataString(address), Uri.EscapeDataString(Subject(bundle)), Uri.EscapeDataString(Body(bundle, attached: false)));
        return Start(url, null);
    }

    private static string Subject(SupportBundle bundle) => "MouseAssist " + AppInfo.Version + ": " + Title(bundle.Kind);

    private static string Body(SupportBundle bundle, bool attached) =>
        "Hallo,\n\nanbei mein MouseAssist-Bericht (" + Title(bundle.Kind) + ").\n\n"
        + (attached
            ? "Die Datei " + Path.GetFileName(bundle.Path) + " ist angehängt."
            : "Bitte die Datei " + Path.GetFileName(bundle.Path) + " aus dem geöffneten Ordner in diese Mail ziehen.")
        + "\n\nGerne hier noch etwas ergänzen:\n\n";

    private static string Slug(FeedbackKind kind) => kind switch
    {
        FeedbackKind.Bug => "fehler",
        FeedbackKind.Idea => "idee",
        FeedbackKind.Results => "ergebnisse",
        _ => "absturz",
    };

    private static bool Start(string file, string? args)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(file) { Arguments = args ?? string.Empty, UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
