namespace MouseAssist.Core.Settings;

/// <summary>
/// Native Windows-Mauseinstellungen, die MouseAssist vorschlagen und ändern darf. Pixelwerte sind die gespeicherten
/// Windows-Werte (bei 100 % Skalierung); Windows skaliert sie für DPI-bewusste Anwendungen.
/// </summary>
/// <param name="DoubleClickTimeMs">Doppelklickzeit; Systemsteuerung erlaubt 200–900 ms.</param>
/// <param name="DoubleClickWidth">Breite des Doppelklick-Bereichs (zentriert um den ersten Klick).</param>
/// <param name="DoubleClickHeight">Höhe des Doppelklick-Bereichs.</param>
/// <param name="DragWidth">Ziehen beginnt nach mehr als dieser horizontalen Bewegung.</param>
/// <param name="DragHeight">Ziehen beginnt nach mehr als dieser vertikalen Bewegung.</param>
/// <param name="PointerSpeed">Zeigergeschwindigkeit 1–20, Standard 10.</param>
/// <param name="EnhancePointerPrecision">„Zeigerbeschleunigung verbessern“.</param>
public sealed record MouseSettings(
    int DoubleClickTimeMs,
    int DoubleClickWidth,
    int DoubleClickHeight,
    int DragWidth,
    int DragHeight,
    int PointerSpeed,
    bool EnhancePointerPrecision)
{
    public const int MinDoubleClickTimeMs = 200;
    public const int MaxDoubleClickTimeMs = 900;
    public const int MinPointerSpeed = 1;
    public const int MaxPointerSpeed = 20;
}

/// <summary>Lesen und Schreiben der nativen Einstellungen (Implementierung in MouseAssist.Windows).</summary>
public interface IMouseSettingsAccess
{
    MouseSettings Read();

    /// <summary>Schreibt nur geänderte Werte dauerhaft; false, wenn ein Wert nicht gesetzt werden konnte.</summary>
    bool Apply(MouseSettings settings);
}
