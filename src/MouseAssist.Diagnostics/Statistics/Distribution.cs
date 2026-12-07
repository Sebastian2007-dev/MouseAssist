namespace MouseAssist.Diagnostics.Statistics;

/// <summary>
/// Beschreibende Kennzahlen einer Stichprobe. Perzentile mit linearer Interpolation zwischen benachbarten Rängen
/// (Hyndman-Fan Typ 7, entspricht Excel PERCENTILE.INC und numpy-Standard). Bei kleinen Stichproben sind P90/P95
/// kaum belastbar; deshalb immer mit <see cref="Count"/> berichten.
/// </summary>
public sealed record Distribution(int Count, double Min, double Max, double Mean, double Median, double P90, double P95)
{
    /// <summary>Kennzahlen der Werte; null bei leerer Stichprobe.</summary>
    /// <exception cref="ArgumentException">Bei NaN oder unendlichen Werten.</exception>
    public static Distribution? Of(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var sorted = values.ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }

        if (sorted.Any(v => !double.IsFinite(v)))
        {
            throw new ArgumentException("Nur endliche Werte erlaubt.", nameof(values));
        }

        Array.Sort(sorted);
        return new Distribution(
            sorted.Length,
            sorted[0],
            sorted[^1],
            sorted.Average(),
            Percentile(sorted, 0.5),
            Percentile(sorted, 0.9),
            Percentile(sorted, 0.95));
    }

    /// <summary>Perzentil <paramref name="p"/> (0–1) einer aufsteigend sortierten, nicht leeren Stichprobe.</summary>
    public static double Percentile(IReadOnlyList<double> sorted, double p)
    {
        ArgumentNullException.ThrowIfNull(sorted);
        if (sorted.Count == 0)
        {
            throw new ArgumentException("Stichprobe ist leer.", nameof(sorted));
        }

        if (double.IsNaN(p) || p < 0 || p > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(p), p, "Perzentil muss zwischen 0 und 1 liegen.");
        }

        var position = p * (sorted.Count - 1);
        var lower = (int)Math.Floor(position);
        var upper = (int)Math.Ceiling(position);
        return sorted[lower] + ((position - lower) * (sorted[upper] - sorted[lower]));
    }
}
