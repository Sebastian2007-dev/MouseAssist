using MouseAssist.Core.Time;

namespace MouseAssist.Tests.Core.Time;

public class MonotonicTimestampTests
{
    [Fact]
    public void Difference_of_timestamps_is_time_span()
    {
        var earlier = MonotonicTimestamp.FromTimeSpan(TimeSpan.FromMilliseconds(100));
        var later = earlier + TimeSpan.FromMilliseconds(250);

        Assert.Equal(TimeSpan.FromMilliseconds(250), later - earlier);
        Assert.Equal(TimeSpan.FromMilliseconds(-250), earlier - later);
    }

    [Fact]
    public void Comparison_operators_follow_ticks()
    {
        var a = new MonotonicTimestamp(10);
        var b = new MonotonicTimestamp(20);

        Assert.True(a < b);
        Assert.True(b > a);
        Assert.True(a <= new MonotonicTimestamp(10));
        Assert.True(a >= new MonotonicTimestamp(10));
        Assert.Equal(-1, a.CompareTo(b));
    }

    [Theory]
    [InlineData(10_000_000L, 10_000_000L, 10_000_000L)] // Frequenz = TimeSpan-Ticks: unverändert
    [InlineData(3_000_000L, 3_000_000L, 10_000_000L)]   // 1 s bei 3 MHz
    [InlineData(1_000L, 1_000L, 10_000_000L)]           // 1 s bei 1 kHz
    public void FromStopwatchTicks_converts_to_100ns_ticks(long timestamp, long frequency, long expectedTicks)
    {
        Assert.Equal(expectedTicks, MonotonicTimestamp.FromStopwatchTicks(timestamp, frequency).Ticks);
    }

    [Fact]
    public void FromStopwatchTicks_does_not_overflow_after_long_uptime()
    {
        const long frequency = 24_000_000; // typische QPC-Frequenz
        var uptime = TimeSpan.FromDays(400);
        var timestamp = (long)uptime.TotalSeconds * frequency;

        Assert.Equal(uptime.Ticks, MonotonicTimestamp.FromStopwatchTicks(timestamp, frequency).Ticks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FromStopwatchTicks_rejects_invalid_frequency(long frequency)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MonotonicTimestamp.FromStopwatchTicks(1, frequency));
    }

    [Fact]
    public void Now_uses_time_provider_timestamp()
    {
        var provider = new FixedTimeProvider(timestamp: 5_000, frequency: 1_000);

        Assert.Equal(TimeSpan.FromSeconds(5).Ticks, MonotonicTimestamp.Now(provider).Ticks);
    }

    [Fact]
    public void Now_with_system_provider_is_monotonic()
    {
        var first = MonotonicTimestamp.Now(TimeProvider.System);
        var second = MonotonicTimestamp.Now(TimeProvider.System);

        Assert.True(second >= first);
    }

    private sealed class FixedTimeProvider(long timestamp, long frequency) : TimeProvider
    {
        public override long TimestampFrequency => frequency;

        public override long GetTimestamp() => timestamp;
    }
}
