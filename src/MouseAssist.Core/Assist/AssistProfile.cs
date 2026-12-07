using MouseAssist.Core.Gestures;

namespace MouseAssist.Core.Assist;

/// <summary>
/// Verstärkung je Bewegungsrichtung (Bildschirmachsen; y wächst nach unten). Wird je Achse und Vorzeichen angewendet,
/// dadurch stetig auch für schräge Bewegungen. 1 = unverändert.
/// </summary>
public sealed record DirectionalGain(double Right = 1, double Left = 1, double Up = 1, double Down = 1)
{
    public const double Min = 0.5;
    public const double Max = 2;

    public static DirectionalGain Neutral { get; } = new();

    public bool IsNeutral => Right == 1 && Left == 1 && Up == 1 && Down == 1;

    public bool IsValid => new[] { Right, Left, Up, Down }.All(g => g is >= Min and <= Max);
}

/// <summary>
/// Präzisionsbremse (A10): unterhalb von <see cref="SlowSpeed"/> wird die Bewegung mit <see cref="Factor"/> verkleinert,
/// bis zur doppelten Geschwindigkeit linear auf 1 übergehend. Schnelle Bewegungen bleiben unverändert.
/// </summary>
/// <param name="SlowSpeed">Physische Pixel je Sekunde.</param>
/// <param name="Factor">0,3–1.</param>
public sealed record PrecisionBrake(double SlowSpeed, double Factor)
{
    public bool IsValid => SlowSpeed is > 0 and <= 5000 && Factor is >= 0.3 and <= 1;
}

/// <summary>
/// Klickstabilisierung (A03): nach Down hält der Dienst den Zeiger bis <see cref="Radius"/> und längstens
/// <see cref="HoldMs"/> fest, optional nach Up <see cref="ReleaseHoldMs"/> für einen zweiten Klick am selben Ort.
/// </summary>
/// <param name="Radius">Physische Pixel, 2–24.</param>
/// <param name="HoldMs">50–600 ms.</param>
/// <param name="ReleaseHoldMs">0 (aus) bis 500 ms.</param>
public sealed record ClickHold(int Radius, int HoldMs, int ReleaseHoldMs = 0)
{
    public bool IsValid => Radius is >= 2 and <= 24 && HoldMs is >= 50 and <= 600 && ReleaseHoldMs is >= 0 and <= 500;

    public ClickStabilizationOptions ToOptions() =>
        new(Radius, TimeSpan.FromMilliseconds(HoldMs), TimeSpan.FromMilliseconds(ReleaseHoldMs));
}

/// <summary>
/// Vom Nutzer im Test-Hub bestätigte Anpassung für den Hintergrunddienst. Ohne <see cref="Enabled"/> oder mit
/// ungültigen Werten filtert der Dienst nichts.
/// </summary>
public sealed record AssistProfile
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    public bool Enabled { get; init; }

    public DirectionalGain Gain { get; init; } = DirectionalGain.Neutral;

    public PrecisionBrake? Brake { get; init; }

    public ClickHold? Click { get; init; }

    /// <summary>
    /// Drehausgleich (A09) in Grad: die Bewegung wird um −Wert gedreht. Positiv = die Hand zieht im Uhrzeigersinn
    /// (Ende rechts der Bewegungsrichtung). 0 = aus, gültig bis ±<see cref="MaxRotation"/>.
    /// </summary>
    public double Rotation { get; init; }

    public const double MaxRotation = 20;

    /// <summary>Der Dienst formt Bewegungen (Verstärkung, Bremse oder Drehung), nicht nur Klickstabilisierung.</summary>
    public bool ShapesMovement => !Gain.IsNeutral || Brake is not null || Rotation != 0;

    public static AssistProfile Off { get; } = new();

    public bool IsValid => Version == CurrentVersion && Gain.IsValid && (Brake is null || Brake.IsValid) && (Click is null || Click.IsValid) && Math.Abs(Rotation) <= MaxRotation;

    /// <summary>Es gibt etwas zu tun: eingeschaltet, gültig und nicht neutral.</summary>
    public bool IsActive => Enabled && IsValid && (ShapesMovement || Click is not null);
}
