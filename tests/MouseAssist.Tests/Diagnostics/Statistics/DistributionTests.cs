using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Tests.Diagnostics.Statistics;

public class DistributionTests
{
    [Fact]
    public void Empty_sample_has_no_distribution() => Assert.Null(Distribution.Of([]));

    [Fact]
    public void Single_value_is_every_percentile()
    {
        var d = Distribution.Of([7.5])!;

        Assert.Equal(1, d.Count);
        Assert.Equal(7.5, d.Min);
        Assert.Equal(7.5, d.Median);
        Assert.Equal(7.5, d.P95);
        Assert.Equal(7.5, d.Max);
    }

    [Fact]
    public void Percentiles_interpolate_linearly_like_excel_percentile_inc()
    {
        // Unsortierte Eingabe; sortiert 1, 2, 3, 4.
        var d = Distribution.Of([4, 1, 3, 2])!;

        Assert.Equal(2.5, d.Median, 10);
        Assert.Equal(3.7, d.P90, 10);  // Position 0,9 × 3 = 2,7
        Assert.Equal(3.85, d.P95, 10); // Position 2,85
        Assert.Equal(2.5, d.Mean, 10);
        Assert.Equal(1, d.Min);
        Assert.Equal(4, d.Max);
    }

    [Fact]
    public void Odd_count_median_is_middle_value() => Assert.Equal(5, Distribution.Of([9, 1, 5])!.Median);

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Non_finite_values_are_rejected(double bad) => Assert.Throws<ArgumentException>(() => Distribution.Of([1, bad]));

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Percentile_outside_range_is_rejected(double p) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Distribution.Percentile([1.0, 2.0], p));

    [Fact]
    public void Percentile_bounds_are_min_and_max()
    {
        double[] sorted = [1, 5, 10];

        Assert.Equal(1, Distribution.Percentile(sorted, 0));
        Assert.Equal(10, Distribution.Percentile(sorted, 1));
    }
}
