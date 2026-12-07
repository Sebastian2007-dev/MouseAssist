namespace MouseAssist.Core.Time;

/// <summary>
/// Zeitpunkt auf einer monotonen Uhr in 100-ns-Ticks seit einem beliebigen Ursprung.
/// Nur Differenzen zwischen Zeitpunkten derselben Uhr sind aussagekräftig; keine Wanduhrzeit,
/// damit Zeitumstellung oder Uhrsynchronisation Gestenerkennung und Messungen nicht verfälschen.
/// </summary>
public readonly record struct MonotonicTimestamp(long Ticks) : IComparable<MonotonicTimestamp>
{
    public static MonotonicTimestamp Zero => default;

    public static MonotonicTimestamp FromTimeSpan(TimeSpan offsetFromOrigin) => new(offsetFromOrigin.Ticks);

    /// <summary>Rechnet einen Zeitstempel mit beliebiger Frequenz (z. B. Stopwatch/QPC) in 100-ns-Ticks um.</summary>
    public static MonotonicTimestamp FromStopwatchTicks(long timestamp, long frequency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequency);

        if (frequency == TimeSpan.TicksPerSecond)
        {
            return new MonotonicTimestamp(timestamp);
        }

        // Int128 verhindert Überlauf bei langer Systemlaufzeit.
        return new MonotonicTimestamp((long)((Int128)timestamp * TimeSpan.TicksPerSecond / frequency));
    }

    /// <summary>Aktueller Zeitpunkt der monotonen Uhr des <paramref name="timeProvider"/>.</summary>
    public static MonotonicTimestamp Now(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return FromStopwatchTicks(timeProvider.GetTimestamp(), timeProvider.TimestampFrequency);
    }

    public MonotonicTimestamp Add(TimeSpan duration) => new(Ticks + duration.Ticks);

    public MonotonicTimestamp Subtract(TimeSpan duration) => new(Ticks - duration.Ticks);

    /// <summary>Zeitspanne von <paramref name="earlier"/> bis zu diesem Zeitpunkt (negativ, falls später).</summary>
    public TimeSpan Subtract(MonotonicTimestamp earlier) => TimeSpan.FromTicks(Ticks - earlier.Ticks);

    public int CompareTo(MonotonicTimestamp other) => Ticks.CompareTo(other.Ticks);

    public override string ToString() => TimeSpan.FromTicks(Ticks).ToString("c", System.Globalization.CultureInfo.InvariantCulture);

    public static MonotonicTimestamp operator +(MonotonicTimestamp timestamp, TimeSpan duration) => timestamp.Add(duration);

    public static MonotonicTimestamp operator -(MonotonicTimestamp timestamp, TimeSpan duration) => timestamp.Subtract(duration);

    public static TimeSpan operator -(MonotonicTimestamp later, MonotonicTimestamp earlier) => later.Subtract(earlier);

    public static bool operator <(MonotonicTimestamp left, MonotonicTimestamp right) => left.Ticks < right.Ticks;

    public static bool operator >(MonotonicTimestamp left, MonotonicTimestamp right) => left.Ticks > right.Ticks;

    public static bool operator <=(MonotonicTimestamp left, MonotonicTimestamp right) => left.Ticks <= right.Ticks;

    public static bool operator >=(MonotonicTimestamp left, MonotonicTimestamp right) => left.Ticks >= right.Ticks;
}
