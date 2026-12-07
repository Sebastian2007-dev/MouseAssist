using MouseAssist.Core.Input;

namespace MouseAssist.Tests.Core.Input;

public class ScreenPointTests
{
    [Fact]
    public void Distance_is_euclidean()
    {
        Assert.Equal(5.0, new ScreenPoint(0, 0).DistanceTo(new ScreenPoint(3, 4)));
    }

    [Fact]
    public void Distance_works_across_negative_coordinates()
    {
        // Monitor links vom Hauptmonitor
        Assert.Equal(5.0, new ScreenPoint(-2, -2).DistanceTo(new ScreenPoint(1, 2)));
    }

    [Fact]
    public void Distance_does_not_overflow_at_int_extremes()
    {
        var distance = new ScreenPoint(int.MinValue, 0).DistanceTo(new ScreenPoint(int.MaxValue, 0));

        Assert.Equal((double)uint.MaxValue, distance);
    }

    [Theory]
    [InlineData(3, 4, 5, true)]   // genau auf der Grenze zählt als innerhalb
    [InlineData(3, 4, 4, false)]
    [InlineData(0, 0, 0, true)]   // Nullbewegung
    [InlineData(-3, -4, 5, true)]
    public void IsWithin_is_inclusive_at_boundary(int x, int y, int radius, bool expected)
    {
        Assert.Equal(expected, new ScreenPoint(x, y).IsWithin(new ScreenPoint(0, 0), radius));
    }

    [Fact]
    public void IsWithin_rejects_negative_radius()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenPoint(0, 0).IsWithin(new ScreenPoint(0, 0), -1));
    }

    [Fact]
    public void IsWithin_does_not_overflow_at_int_extremes()
    {
        Assert.False(new ScreenPoint(int.MinValue, int.MinValue).IsWithin(new ScreenPoint(int.MaxValue, int.MaxValue), int.MaxValue));
    }
}
