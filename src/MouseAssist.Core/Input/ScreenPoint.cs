namespace MouseAssist.Core.Input;

/// <summary>
/// Position in physischen Pixeln im virtuellen Bildschirm (alle Monitore).
/// Negative Koordinaten sind gültig (Monitor links von bzw. über dem Hauptmonitor).
/// </summary>
public readonly record struct ScreenPoint(int X, int Y)
{
    public ScreenPoint Offset(int dx, int dy) => new(X + dx, Y + dy);

    /// <summary>Euklidische Distanz in Pixeln.</summary>
    public double DistanceTo(ScreenPoint other)
    {
        double dx = (long)X - other.X;
        double dy = (long)Y - other.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>
    /// Exakter ganzzahliger Vergleich: true, wenn die Distanz höchstens <paramref name="radius"/> beträgt
    /// (Gleichheit zählt als innerhalb). Für Toleranzgrenzen statt <see cref="DistanceTo"/> verwenden.
    /// </summary>
    public bool IsWithin(ScreenPoint center, int radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        Int128 dx = (long)X - center.X;
        Int128 dy = (long)Y - center.Y;
        Int128 r = radius;
        return (dx * dx) + (dy * dy) <= r * r;
    }

    public override string ToString() => $"({X}, {Y})";
}
