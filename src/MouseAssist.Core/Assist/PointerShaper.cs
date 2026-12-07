namespace MouseAssist.Core.Assist;

/// <summary>
/// Formt eine Zeigerbewegung nach dem Profil: Verstärkung je Richtung und Präzisionsbremse. Bruchteile werden je Achse
/// mitgeführt, damit langsame Bewegungen nicht verloren gehen; nach einer Pause verfallen sie. Rein rechnerisch und
/// deterministisch; ein Aufrufer (Hook-Thread).
/// </summary>
public sealed class PointerShaper
{
    /// <summary>Zeitfenster für die Geschwindigkeitsschätzung.</summary>
    public const int SpeedWindowMs = 40;

    /// <summary>Nach so langer Ruhe verfallen Bruchteile und Geschwindigkeit.</summary>
    public const int IdleResetMs = 150;

    private readonly AssistProfile _profile;
    private readonly Queue<(long Time, double Distance)> _window = new();
    private double _windowDistance;
    private double _restX;
    private double _restY;
    private long? _lastTime;

    public PointerShaper(AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
    }

    public AssistProfile Profile => _profile;

    /// <summary>Geschwindigkeit der letzten <see cref="SpeedWindowMs"/> in Pixel je Sekunde (vor der Formung).</summary>
    public double Speed { get; private set; }

    /// <param name="dx">Bewegung, die Windows ausführen würde (nach eigener Beschleunigung).</param>
    /// <param name="timeMs">Ereigniszeit in Millisekunden (monoton, z. B. MSLLHOOKSTRUCT.time).</param>
    public (int Dx, int Dy) Shape(int dx, int dy, long timeMs)
    {
        if (_lastTime is { } last && (timeMs - last > IdleResetMs || timeMs < last))
        {
            _window.Clear();
            _windowDistance = 0;
            _restX = 0;
            _restY = 0;
        }

        _lastTime = timeMs;
        UpdateSpeed(Math.Sqrt(((double)dx * dx) + ((double)dy * dy)), timeMs);

        if (!_profile.IsActive)
        {
            return (dx, dy);
        }

        var brake = BrakeFactor();
        var gx = dx > 0 ? _profile.Gain.Right : _profile.Gain.Left;
        var gy = dy > 0 ? _profile.Gain.Down : _profile.Gain.Up;
        var x = (dx * gx * brake) + _restX;
        var y = (dy * gy * brake) + _restY;
        var ox = (int)Math.Truncate(x);
        var oy = (int)Math.Truncate(y);
        _restX = x - ox;
        _restY = y - oy;
        return (ox, oy);
    }

    private double BrakeFactor()
    {
        if (_profile.Brake is not { } brake)
        {
            return 1;
        }

        if (Speed <= brake.SlowSpeed)
        {
            return brake.Factor;
        }

        if (Speed >= 2 * brake.SlowSpeed)
        {
            return 1;
        }

        var t = (Speed - brake.SlowSpeed) / brake.SlowSpeed;
        return brake.Factor + ((1 - brake.Factor) * t);
    }

    private void UpdateSpeed(double distance, long timeMs)
    {
        _window.Enqueue((timeMs, distance));
        _windowDistance += distance;
        while (_window.Count > 0 && timeMs - _window.Peek().Time > SpeedWindowMs)
        {
            _windowDistance -= _window.Dequeue().Distance;
        }

        // Mindestens 8 ms ansetzen: Hook-Zeiten haben Millisekunden-Auflösung, sonst explodiert die Schätzung.
        var span = Math.Max(8, timeMs - _window.Peek().Time);
        Speed = Math.Max(0, _windowDistance) * 1000 / span;
    }
}
