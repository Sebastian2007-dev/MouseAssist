using MouseAssist.Storage.Profiles;
using MouseAssist.Storage.Settings;

namespace MouseAssist.Tests.Storage;

public sealed class UserProfileStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(1));

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mouseassist-tests-" + Guid.NewGuid().ToString("N"));

    private string ProfilePath => Path.Combine(_dir, "profile.json");

    [Fact]
    public void Missing_profile_loads_as_null()
    {
        var store = new UserProfileStore(ProfilePath);
        Assert.Null(store.Load());
        Assert.Equal(ProfileLoadState.Missing, store.LastState);
    }

    [Fact]
    public void Profile_round_trips_with_sessions_history_and_device()
    {
        var store = new UserProfileStore(ProfilePath);
        var row = new StoredRow("singleClick", 3, false, false, "Success", true, 412.5,
            new Dictionary<string, double> { ["targetSizePx"] = 32 }, new Dictionary<string, double> { ["maxDriftPx"] = 2.5 });
        var profile = UserProfile.New(T0)
            .WithSession(new StoredSession("clicks", T0, 42, "Completed", 20, [row]), T0)
            .WithHistory(new HistoryEntry(T0.AddMinutes(5), "Behalten", ["Doppelklickzeit 500 → 600 ms"], [new GradeChange("clicks", 3.2, 2.1)]))
            with { Device = new DeviceContext(["aabbcc"], 1.25) };

        Assert.True(store.Save(profile));
        var loaded = new UserProfileStore(ProfilePath).Load();

        Assert.NotNull(loaded);
        Assert.Equal(UserProfile.CurrentVersion, loaded.Version);
        Assert.Equal(T0.AddMinutes(5), loaded.Updated);
        var session = Assert.Single(loaded.Sessions);
        Assert.Equal(42, session.Seed);
        var stored = Assert.Single(session.Rows);
        Assert.Equal(412.5, stored.DurationMs);
        Assert.Equal(2.5, stored.Metrics["maxDriftPx"]);
        Assert.Equal(32, stored.Conditions["targetSizePx"]);
        var entry = Assert.Single(loaded.History);
        Assert.Equal("Behalten", entry.Kind);
        Assert.Equal(new GradeChange("clicks", 3.2, 2.1), Assert.Single(entry.Grades));
        Assert.Equal(1.25, loaded.Device!.DpiScale);
        Assert.Equal(["aabbcc"], loaded.Device.Devices);
        Assert.False(File.Exists(ProfilePath + ".tmp"));
    }

    [Fact]
    public void Newer_version_is_never_overwritten()
    {
        Directory.CreateDirectory(_dir);
        const string Newer = "{\"Version\": 99, \"Sessions\": [], \"History\": []}";
        File.WriteAllText(ProfilePath, Newer);
        var store = new UserProfileStore(ProfilePath);

        Assert.Null(store.Load());
        Assert.Equal(ProfileLoadState.NewerVersion, store.LastState);
        Assert.False(store.Save(UserProfile.New(T0)));
        Assert.Equal(Newer, File.ReadAllText(ProfilePath));
    }

    [Fact]
    public void Corrupt_profile_is_backed_up_before_replacing()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(ProfilePath, "{kaputt");
        var store = new UserProfileStore(ProfilePath);

        Assert.Null(store.Load());
        Assert.Equal(ProfileLoadState.Corrupt, store.LastState);
        Assert.True(store.Save(UserProfile.New(T0)));
        Assert.Equal("{kaputt", File.ReadAllText(ProfilePath + ".bak"));
        Assert.NotNull(new UserProfileStore(ProfilePath).Load());
    }

    [Fact]
    public void Delete_removes_the_profile()
    {
        var store = new UserProfileStore(ProfilePath);
        Assert.True(store.Save(UserProfile.New(T0)));
        Assert.True(store.Delete());
        Assert.False(File.Exists(ProfilePath));
        Assert.True(store.Delete());
    }

    [Fact]
    public void Session_per_test_is_replaced_and_history_is_bounded()
    {
        var profile = UserProfile.New(T0)
            .WithSession(new StoredSession("aim", T0, 1, "Completed", 10, []), T0)
            .WithSession(new StoredSession("aim", T0.AddDays(1), 2, "Completed", 10, []), T0.AddDays(1));
        Assert.Equal(2, Assert.Single(profile.Sessions).Seed);

        for (var i = 0; i < UserProfile.MaxHistory + 5; i++)
        {
            profile = profile.WithHistory(new HistoryEntry(T0.AddMinutes(i), "Nachtest " + i, [], []));
        }

        Assert.Equal(UserProfile.MaxHistory, profile.History.Count);
        Assert.Equal("Nachtest 5", profile.History[0].Kind);
        Assert.Equal("Nachtest " + (UserProfile.MaxHistory + 4), profile.History[^1].Kind);
    }

    [Fact]
    public void Device_context_compares_devices_unordered_and_scale_with_tolerance()
    {
        var a = new DeviceContext(["b", "a"], 1.0);
        Assert.True(a.SameDevices(new DeviceContext(["a", "b"], 1.5)));
        Assert.False(a.SameDevices(new DeviceContext(["a"], 1.0)));
        Assert.True(a.SameScale(new DeviceContext([], 1.005)));
        Assert.False(a.SameScale(new DeviceContext([], 1.25)));
    }

    [Fact]
    public void Report_lists_history_newest_first_with_grades()
    {
        var profile = UserProfile.New(T0)
            .WithHistory(new HistoryEntry(T0.AddMinutes(1), "Übernommen und nachgetestet", ["Doppelklickzeit 500 → 600 ms"], [new GradeChange("clicks", 3.25, null)]))
            .WithHistory(new HistoryEntry(T0.AddMinutes(2), "A/B-Vergleich", [], [new GradeChange("aim", 2.5, 2.0)]));

        var md = ProfileReport.Markdown(profile, t => t == "clicks" ? "Klicken" : "Zielen");

        Assert.True(md.IndexOf("A/B-Vergleich", StringComparison.Ordinal) < md.IndexOf("Übernommen", StringComparison.Ordinal));
        Assert.Contains("- Doppelklickzeit 500 → 600 ms", md, StringComparison.Ordinal);
        Assert.Contains("| Klicken |", md, StringComparison.Ordinal);
        Assert.Contains("| –", md, StringComparison.Ordinal);
        Assert.Contains("| Zielen |", md, StringComparison.Ordinal);
        Assert.Contains("Noch keine Einträge.", ProfileReport.Markdown(UserProfile.New(T0), t => t), StringComparison.Ordinal);
    }

    [Fact]
    public void Ab_log_delete_removes_the_file()
    {
        var log = new AbLogStore(Path.Combine(_dir, "ab-log.jsonl"));
        Assert.True(log.Append([new AbLogEntry(T0, "AB", "clicks", 3, 2, "Doppelklickzeit")]));
        Assert.Single(log.Load());
        Assert.True(log.Delete());
        Assert.Empty(log.Load());
        Assert.True(log.Delete());
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
