using MouseAssist.Core.Assist;
using MouseAssist.Storage.Settings;

namespace MouseAssist.Tests.Storage;

public sealed class AssistProfileStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mouseassist-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Missing_or_corrupt_profile_means_off()
    {
        var store = new AssistProfileStore(_dir);
        Assert.Equal(AssistProfile.Off, store.LoadProfile());

        Directory.CreateDirectory(_dir);
        File.WriteAllText(store.ProfilePath, "{kaputt");
        Assert.False(store.LoadProfile().IsActive);
    }

    [Fact]
    public void Profile_and_status_round_trip()
    {
        var store = new AssistProfileStore(_dir);
        var profile = AssistProfile.Off with { Enabled = true, Gain = new DirectionalGain(Right: 1.16), Brake = new PrecisionBrake(300, 0.6) };

        Assert.True(store.SaveProfile(profile));
        Assert.True(store.SaveStatus(new AgentStatus(AgentState.Paused, "Pausiert")));

        Assert.Equal(profile, store.LoadProfile());
        Assert.Equal(new AgentStatus(AgentState.Paused, "Pausiert"), store.LoadStatus());
        Assert.Contains("\"Paused\"", File.ReadAllText(store.StatusPath), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
