using MouseAssist.Core.Assist;

namespace MouseAssist.Tests.Core.Assist;

public sealed class PointerShaperTests
{
    private static AssistProfile Gain(double right = 1, double left = 1, double up = 1, double down = 1) =>
        AssistProfile.Off with { Enabled = true, Gain = new DirectionalGain(right, left, up, down) };

    private static (int X, int Y) Sum(PointerShaper shaper, int dx, int dy, int count, int stepMs = 8)
    {
        var (x, y) = (0, 0);
        for (var i = 0; i < count; i++)
        {
            var (ox, oy) = shaper.Shape(dx, dy, i * stepMs);
            x += ox;
            y += oy;
        }

        return (x, y);
    }

    [Fact]
    public void Inactive_profile_passes_movement_unchanged()
    {
        Assert.Equal((50, -30), Sum(new PointerShaper(AssistProfile.Off with { Gain = new DirectionalGain(Right: 2) }), 5, -3, 10));
        Assert.Equal((50, -30), Sum(new PointerShaper(Gain()), 5, -3, 10));
    }

    [Fact]
    public void Gain_applies_per_axis_and_sign()
    {
        var profile = Gain(right: 1.5, up: 0.5);

        Assert.Equal((150, 0), Sum(new PointerShaper(profile), 10, 0, 10));
        Assert.Equal((-100, 0), Sum(new PointerShaper(profile), -10, 0, 10));
        Assert.Equal((0, -50), Sum(new PointerShaper(profile), 0, -10, 10));
        Assert.Equal((0, 100), Sum(new PointerShaper(profile), 0, 10, 10));
    }

    [Fact]
    public void Fractions_carry_over_so_slow_movement_is_not_lost()
    {
        Assert.Equal((13, 0), Sum(new PointerShaper(Gain(right: 1.3)), 1, 0, 10));
    }

    [Fact]
    public void Fractions_expire_after_a_pause()
    {
        var shaper = new PointerShaper(Gain(right: 1.5));
        shaper.Shape(1, 0, 0);

        Assert.Equal((1, 0), shaper.Shape(1, 0, PointerShaper.IdleResetMs + 10));
    }

    [Fact]
    public void Brake_slows_only_slow_movement()
    {
        var profile = AssistProfile.Off with { Enabled = true, Brake = new PrecisionBrake(SlowSpeed: 300, Factor: 0.5) };

        // 1 px je 8 ms = 125 px/s: gebremst.
        Assert.Equal((50, 0), Sum(new PointerShaper(profile), 1, 0, 100));

        // 20 px je 8 ms = 2500 px/s: ab dem zweiten Ereignis ungebremst (erstes Ereignis allein wirkt langsam).
        var (fast, _) = Sum(new PointerShaper(profile), 20, 0, 50);
        Assert.InRange(fast, 980, 1000);
    }

    [Fact]
    public void Invalid_profiles_are_not_active()
    {
        Assert.False((Gain(right: 3)).IsActive);
        Assert.False((AssistProfile.Off with { Enabled = true, Brake = new PrecisionBrake(300, 0.1) }).IsActive);
        Assert.False((Gain(right: 1.2) with { Version = 99 }).IsActive);
    }
}
