using System.Globalization;
using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Statistics;

namespace MouseAssist.Diagnostics.RawInput;

/// <summary>Tastenwechsel einer Raw-Input-Meldung; Werte wie RI_MOUSE_* von Windows.</summary>
[Flags]
public enum RawButtons
{
    None = 0,
    LeftDown = 0x1,
    LeftUp = 0x2,
    RightDown = 0x4,
    RightUp = 0x8,
    MiddleDown = 0x10,
    MiddleUp = 0x20,
    X1Down = 0x40,
    X1Up = 0x80,
    X2Down = 0x100,
    X2Up = 0x200,
}

/// <summary>Eine Raw-Input-Meldung: Gerät, relative Zählimpulse (vor Windows-Beschleunigung), Tastenwechsel.</summary>
/// <param name="Device">null = eingespeist (SendInput, z. B. Hintergrunddienst), kein physisches Gerät.</param>
public sealed record RawMouseSample(MonotonicTimestamp Time, DeviceId? Device, int Dx, int Dy, RawButtons Buttons);

/// <param name="RateHz">Melderate aus dem Median der Abstände bei durchgehender Bewegung; null bei zu wenig Bewegung.</param>
/// <param name="IntervalP95Ms">95. Perzentil dieser Abstände (Gleichmäßigkeit).</param>
/// <param name="Bounces">Taste innerhalb <see cref="RawInputAnalysis.BounceGap"/> nach dem Loslassen erneut gedrückt (Prellen).</param>
/// <param name="ShortPresses">Drücke kürzer als <see cref="RawInputAnalysis.ShortPress"/>.</param>
public sealed record RawDeviceStats(
    DeviceId? Device,
    int Reports,
    int MoveReports,
    double? RateHz,
    double? IntervalP95Ms,
    long Counts,
    int Presses,
    int Bounces,
    int ShortPresses);

/// <summary>
/// Raw-Input-Diagnose (A02): je Gerät Melderate, Gleichmäßigkeit, Zählimpulse und Tastenprellen. Zeitstempel kommen
/// vom Empfang der Nachricht; bei ausgelasteter Oberfläche werden Abstände ungenau (Median ist robust dagegen).
/// </summary>
public static class RawInputAnalysis
{
    /// <summary>Abstände bis hierhin zählen als durchgehende Bewegung.</summary>
    public static readonly TimeSpan ContinuousGap = TimeSpan.FromMilliseconds(50);

    /// <summary>Kürzer kann kein Mensch erneut drücken (schnelle Doppelklicks liegen bei ≥ 60 ms Pause).</summary>
    public static readonly TimeSpan BounceGap = TimeSpan.FromMilliseconds(30);

    public static readonly TimeSpan ShortPress = TimeSpan.FromMilliseconds(15);

    public const int MinIntervals = 20;

    private static readonly (RawButtons Down, RawButtons Up)[] ButtonPairs =
    [
        (RawButtons.LeftDown, RawButtons.LeftUp),
        (RawButtons.RightDown, RawButtons.RightUp),
        (RawButtons.MiddleDown, RawButtons.MiddleUp),
        (RawButtons.X1Down, RawButtons.X1Up),
        (RawButtons.X2Down, RawButtons.X2Up),
    ];

    private static CultureInfo C => CultureInfo.CurrentCulture;

    public static IReadOnlyList<RawDeviceStats> Compute(IEnumerable<RawMouseSample> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        return samples
            .GroupBy(s => s.Device)
            .Select(g => Device(g.Key, g.OrderBy(s => s.Time.Ticks).ToArray()))
            .OrderByDescending(s => s.Reports)
            .ToArray();
    }

    private static RawDeviceStats Device(DeviceId? device, RawMouseSample[] samples)
    {
        var moves = samples.Where(s => s.Dx != 0 || s.Dy != 0).ToArray();
        var intervals = moves.Zip(moves.Skip(1), (a, b) => b.Time - a.Time)
            .Where(d => d <= ContinuousGap)
            .Select(d => d.TotalMilliseconds)
            .ToArray();
        var distribution = intervals.Length >= MinIntervals ? Distribution.Of(intervals) : null;
        double? rate = distribution is { Median: > 0 } ? 1000 / distribution.Median : null;

        int presses = 0, bounces = 0, shorts = 0;
        foreach (var (down, up) in ButtonPairs)
        {
            MonotonicTimestamp? lastDown = null;
            MonotonicTimestamp? lastUp = null;
            foreach (var s in samples)
            {
                if ((s.Buttons & down) != 0)
                {
                    presses++;
                    if (lastUp is { } u && s.Time - u < BounceGap)
                    {
                        bounces++;
                    }

                    lastDown = s.Time;
                }

                if ((s.Buttons & up) != 0)
                {
                    if (lastDown is { } d && s.Time - d < ShortPress)
                    {
                        shorts++;
                    }

                    lastUp = s.Time;
                    lastDown = null;
                }
            }
        }

        return new RawDeviceStats(
            device,
            samples.Length,
            moves.Length,
            rate,
            distribution?.P95,
            moves.Sum(s => (long)Math.Abs(s.Dx) + Math.Abs(s.Dy)),
            presses,
            bounces,
            shorts);
    }

    /// <summary>Verständliche Zeilen je Gerät für die Oberfläche.</summary>
    public static IReadOnlyList<string> Describe(IReadOnlyList<RawDeviceStats> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        if (devices.Count == 0)
        {
            return ["Keine Mausmeldungen empfangen. Bitte während der Messung die Maus bewegen."];
        }

        var lines = new List<string>();
        var number = 0;
        foreach (var d in devices)
        {
            var name = d.Device is null ? "Eingespeiste Bewegungen (z. B. Hintergrunddienst)" : string.Format(C, "Maus {0}", ++number);
            var rate = d.RateHz is { } hz
                ? string.Format(C, "meldet etwa {0:0} mal pro Sekunde (95 % der Abstände ≤ {1:0.0} ms)", hz, d.IntervalP95Ms)
                : "zu wenig durchgehende Bewegung für die Melderate";
            lines.Add(string.Format(C, "{0}: {1}; {2} Meldungen, {3} Zählimpulse, {4} Tastendrücke.", name, rate, d.Reports, d.Counts, d.Presses));
            if (d.Bounces > 0 || d.ShortPresses > 0)
            {
                lines.Add(string.Format(
                    C,
                    "{0}: {1} × Taste innerhalb von {2:0} ms erneut ausgelöst, {3} × extrem kurzer Druck – Hinweis auf eine prellende (abgenutzte) Maustaste; das erzeugt ungewollte Doppelklicks. Eine Software-Entprellung wäre möglich, besser ist meist eine neue Maus.",
                    name,
                    d.Bounces,
                    BounceGap.TotalMilliseconds,
                    d.ShortPresses));
            }
        }

        return lines;
    }
}
