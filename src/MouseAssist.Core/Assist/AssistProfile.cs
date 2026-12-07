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

    public static AssistProfile Off { get; } = new();

    public bool IsValid => Version == CurrentVersion && Gain.IsValid && (Brake is null || Brake.IsValid);

    /// <summary>Es gibt etwas zu tun: eingeschaltet, gültig und nicht neutral.</summary>
    public bool IsActive => Enabled && IsValid && (!Gain.IsNeutral || Brake is not null);
}
