using System.IO.Compression;
using System.Text;
using MouseAssist.Storage.Support;

namespace MouseAssist.Tests.Storage;

public sealed class SupportTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(1));

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mouseassist-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Crash_report_is_pending_until_marked_seen_and_stays_recent()
    {
        var log = new CrashLog(Path.Combine(_dir, "crashes"));
        Assert.Empty(log.Pending());

        var path = log.Write(new InvalidOperationException("kaputt"), "app", "0.1.0", T0);

        Assert.NotNull(path);
        var text = File.ReadAllText(path);
        Assert.Contains("InvalidOperationException: kaputt", text, StringComparison.Ordinal);
        Assert.Contains("Version: 0.1.0", text, StringComparison.Ordinal);
        Assert.Single(log.Pending());

        log.MarkSeen();
        Assert.Empty(log.Pending());
        Assert.Single(log.Recent(30, DateTimeOffset.Now));
    }

    [Fact]
    public void Crash_report_hides_user_profile_and_name()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var text = CrashLog.Redact("Datei " + Path.Combine(profile, "x.txt") + " von " + Environment.UserName);

        Assert.DoesNotContain(profile, text, StringComparison.OrdinalIgnoreCase);
        if (Environment.UserName.Length >= 3)
        {
            Assert.DoesNotContain(Environment.UserName, text, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("%USERPROFILE%", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Seen_crash_reports_are_bounded()
    {
        var log = new CrashLog(Path.Combine(_dir, "crashes"));
        for (var i = 0; i < CrashLog.MaxKept + 3; i++)
        {
            log.Write(new InvalidOperationException("n" + i), "agent", "0.1.0", T0.AddSeconds(i));
            log.MarkSeen();
        }

        Assert.Equal(CrashLog.MaxKept, Directory.GetFiles(Path.Combine(_dir, "crashes", "gesehen")).Length);
    }

    [Fact]
    public void Package_contains_exactly_the_listed_entries_and_skips_missing_files()
    {
        Directory.CreateDirectory(_dir);
        var existing = Path.Combine(_dir, "profile.json");
        File.WriteAllText(existing, "{\"Version\":1}");
        var zip = Path.Combine(_dir, "out", "paket.zip");

        var written = SupportPackage.Create(zip, [
            new SupportEntry("info.txt", Text: "Version 0.1.0 – Größe"),
            new SupportEntry("profil.json", FilePath: existing),
            new SupportEntry("fehlt.json", FilePath: Path.Combine(_dir, "gibt-es-nicht.json")),
        ]);

        Assert.Equal(["info.txt", "profil.json"], written);
        using var archive = ZipFile.OpenRead(zip);
        Assert.Equal(["info.txt", "profil.json"], archive.Entries.Select(e => e.FullName));
        using var reader = new StreamReader(archive.GetEntry("info.txt")!.Open(), Encoding.UTF8);
        Assert.Equal("Version 0.1.0 – Größe", reader.ReadToEnd());
    }

    [Fact]
    public void Prune_keeps_the_newest_packages()
    {
        Directory.CreateDirectory(_dir);
        foreach (var n in new[] { "a-1.zip", "a-2.zip", "a-3.zip" })
        {
            File.WriteAllText(Path.Combine(_dir, n), string.Empty);
        }

        SupportPackage.Prune(_dir, keep: 2);

        Assert.Equal(["a-2.zip", "a-3.zip"], Directory.GetFiles(_dir, "*.zip").Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Address_round_trips_and_is_not_readable_in_the_token()
    {
        const string Address = "beispiel.support@example.org";
        var token = SupportAddress.Encode(Address);

        Assert.DoesNotContain("example", token, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", Encoding.UTF8.GetString(Convert.FromBase64String(token)), StringComparison.Ordinal);
        Assert.Equal(Address, SupportAddress.Decode(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kein base64!")]
    [InlineData("AAAA")]
    public void Invalid_token_means_no_address(string? token) => Assert.Null(SupportAddress.Decode(token));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
