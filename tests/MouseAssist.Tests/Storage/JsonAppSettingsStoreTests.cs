using MouseAssist.Storage.Settings;

namespace MouseAssist.Tests.Storage;

public sealed class JsonAppSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mouseassist-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "sub", "settings.json");

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var settings = new JsonAppSettingsStore(FilePath).Load();

        Assert.Equal(ThemePreference.System, settings.Theme);
        Assert.False(settings.IntroCompleted);
    }

    [Fact]
    public void Save_and_load_round_trip_creates_directory()
    {
        var store = new JsonAppSettingsStore(FilePath);

        Assert.True(store.Save(new AppSettings { Theme = ThemePreference.Dark, IntroCompleted = true }));

        Assert.Equal(new AppSettings { Theme = ThemePreference.Dark, IntroCompleted = true }, store.Load());
        Assert.Contains("\"Dark\"", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void Corrupt_file_gives_defaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ kaputt");

        Assert.Equal(new AppSettings(), new JsonAppSettingsStore(FilePath).Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
