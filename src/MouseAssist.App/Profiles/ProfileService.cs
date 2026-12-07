using System.Globalization;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Storage.Profiles;

namespace MouseAssist.App.Profiles;

/// <summary>Hinweis auf einen anderen Gerätekontext als bei der letzten Messung (P04).</summary>
internal sealed record DeviceNotice(string Title, string Text);

/// <summary>
/// Verbindet das lokale <see cref="UserProfile"/> mit dem Hub (P01–P04): speichert die letzte Sitzung je Test ohne
/// Rohereignisse, führt den Verlauf und vergleicht den Gerätekontext. Schreibfehler machen die App nicht unbenutzbar.
/// </summary>
internal sealed class ProfileService
{
    private readonly UserProfileStore _store;
    private readonly Func<DeviceContext> _readDevice;
    private readonly TimeProvider _time;
    private UserProfile _profile;

    public ProfileService(UserProfileStore store, Func<DeviceContext> readDevice, TimeProvider time)
    {
        _store = store;
        _readDevice = readDevice;
        _time = time;
        _profile = store.Load() ?? UserProfile.New(time.GetLocalNow());
    }

    public UserProfile Profile => _profile;

    public ProfileLoadState LoadState => _store.LastState;

    public string FilePath => _store.FilePath;

    public bool HasData => _profile.Sessions.Count > 0 || _profile.History.Count > 0;

    /// <summary>Gespeicherte letzte Sitzung eines Tests als Bericht (ohne Rohereignisse); null, wenn keine.</summary>
    public SessionReport? Session(string testKey)
    {
        var s = _profile.Sessions.FirstOrDefault(x => x.TestKey == testKey);
        return s is null ? null : new SessionReport(testKey, s.Seed, s.State, s.TotalTrials, s.Rows.Select(ToRow).ToArray());
    }

    public DateTimeOffset? Recorded(string testKey) => _profile.Sessions.FirstOrDefault(x => x.TestKey == testKey)?.Recorded;

    /// <summary>Neue Messung übernehmen; der Gerätekontext folgt immer der letzten Messung.</summary>
    public void RecordSession(string testKey, SessionReport? report)
    {
        if (report is null || report.Trials.Count == 0)
        {
            return;
        }

        var now = _time.GetLocalNow();
        var stored = new StoredSession(testKey, now, report.Seed, report.State, report.PlannedTrials, report.Trials.Select(FromRow).ToArray());
        Save(_profile.WithSession(stored, now) with { Device = _readDevice() });
    }

    public void AddHistory(string kind, IEnumerable<string> changes, IEnumerable<GradeChange> grades) =>
        Save(_profile.WithHistory(new HistoryEntry(_time.GetLocalNow(), kind, changes.ToArray(), grades.ToArray())));

    /// <summary>Anderer Gerätekontext als bei der letzten Messung; null, wenn gleich oder noch nichts gemessen.</summary>
    public DeviceNotice? CheckDevice()
    {
        if (_profile.Device is not { } stored || _profile.Sessions.Count == 0)
        {
            return null;
        }

        var current = _readDevice();
        if (current.Devices.Count > 0 && !stored.SameDevices(current))
        {
            var added = current.Devices.Except(stored.Devices).Count();
            var missing = stored.Devices.Except(current.Devices).Count();
            return new DeviceNotice(
                "Andere Maus erkannt?",
                string.Format(
                    CultureInfo.CurrentCulture,
                    "Seit der letzten Messung hat sich an den Zeigegeräten etwas geändert ({0} neu, {1} nicht mehr da). Die Ergebnisse und Anpassungen beruhen auf dem alten Gerät; mit einer anderen Maus besser neu testen.",
                    added,
                    missing));
        }

        if (!stored.SameScale(current))
        {
            return new DeviceNotice(
                "Bildschirmskalierung geändert",
                string.Format(CultureInfo.CurrentCulture, "Gemessen wurde bei {0:P0}, jetzt sind es {1:P0}. Abstände in Pixeln passen dann nicht mehr genau – besser neu testen.", stored.DpiScale, current.DpiScale));
        }

        return null;
    }

    /// <summary>„Passt so“: aktuellen Gerätekontext für das Profil übernehmen.</summary>
    public void AdoptCurrentDevice()
    {
        Save(_profile with { Device = _readDevice() });
        AddHistory("Gerät übernommen", ["Aktuelle Maus/Skalierung ohne neue Messung übernommen"], []);
    }

    /// <summary>Profil mit Messungen und Verlauf löschen (P01).</summary>
    public bool Reset()
    {
        var ok = _store.Delete();
        _profile = UserProfile.New(_time.GetLocalNow());
        return ok;
    }

    private void Save(UserProfile profile)
    {
        _profile = profile;
        _store.Save(profile);
    }

    private static StoredRow FromRow(TrialResultRow r) =>
        new(r.Task, r.TrialIndex, r.IsPractice, r.Skipped, r.Outcome, r.IsSuccess, r.Duration.TotalMilliseconds,
            new Dictionary<string, double>(r.Conditions), new Dictionary<string, double>(r.Metrics));

    private static TrialResultRow ToRow(StoredRow r) =>
        new(r.Task, r.TrialIndex, r.IsPractice, r.Skipped, r.Outcome, r.IsSuccess,
            MonotonicTimestamp.Zero, MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(r.DurationMs)),
            r.Conditions, r.Metrics, []);
}
