using MouseAssist.Core.Input;

namespace MouseAssist.Tests.Core.Input;

public class ScreenRectTests
{
    [Theory]
    [InlineData(10, 10, true)]   // linke obere Ecke gehört dazu
    [InlineData(19, 19, true)]   // letztes Pixel
    [InlineData(20, 10, false)]  // rechte Kante gehört nicht dazu
    [InlineData(10, 20, false)]
    [InlineData(9, 10, false)]
    public void Contains_is_half_open(int x, int y, bool expected)
    {
        Assert.Equal(expected, new ScreenRect(10, 10, 10, 10).Contains(new ScreenPoint(x, y)));
    }

    [Fact]
    public void Works_with_negative_coordinates()
    {
        var rect = ScreenRect.FromEdges(-1920, -100, -1820, 0);

        Assert.Equal(100, rect.Width);
        Assert.True(rect.Contains(new ScreenPoint(-1900, -50)));
        Assert.Equal(new ScreenPoint(-1870, -50), rect.Center);
    }

    [Fact]
    public void Empty_rect_contains_nothing()
    {
        Assert.False(new ScreenRect(0, 0, 0, 0).Contains(new ScreenPoint(0, 0)));
    }

    [Fact]
    public void Negative_size_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenRect(0, 0, -1, 1));
    }
}
