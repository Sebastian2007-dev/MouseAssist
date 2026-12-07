using MouseAssist.Core.Time;

namespace MouseAssist.Core.Input;

/// <summary>
/// Schwellen, mit denen Windows Doppelklick und Drag-Beginn erkennt (GetDoubleClickTime, SM_CXDOUBLECLK/SM_CYDOUBLECLK,
/// SM_CXDRAG/SM_CYDRAG). Als Parameter modelliert, damit Messungen mit den aktuellen Werten bewertet und mit
/// Kandidatenwerten erneut ausgewertet werden können. Pixelwerte in denselben Einheiten wie die Ereigniskoordinaten.
/// <para>
/// Nachbildung des Windows-Verhaltens (zu validieren, Abweichungen je Anwendung möglich):
/// Doppelklick, wenn Down2 − Down1 kleiner als die Doppelklickzeit ist und Down2 im Rechteck der Größe
/// Breite×Höhe zentriert um Down1 liegt. Drag beginnt, sobald der Zeiger sich horizontal mehr als
/// <see cref="DragWidth"/> oder vertikal mehr als <see cref="DragHeight"/> Pixel von Down entfernt.
/// </para>
/// </summary>
public sealed record GestureThresholds
{
    public GestureThresholds(TimeSpan doubleClickTime, int doubleClickWidth, int doubleClickHeight, int dragWidth, int dragHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(doubleClickTime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(doubleClickWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(doubleClickHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(dragWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(dragHeight);
        DoubleClickTime = doubleClickTime;
        DoubleClickWidth = doubleClickWidth;
        DoubleClickHeight = doubleClickHeight;
        DragWidth = dragWidth;
        DragHeight = dragHeight;
    }

    /// <summary>Windows-Standardwerte bei 100 % Skalierung (500 ms, 4 px).</summary>
    public static GestureThresholds WindowsDefaults { get; } = new(TimeSpan.FromMilliseconds(500), 4, 4, 4, 4);

    public TimeSpan DoubleClickTime { get; }

    public int DoubleClickWidth { get; }

    public int DoubleClickHeight { get; }

    public int DragWidth { get; }

    public int DragHeight { get; }

    public bool IsWithinDoubleClickTime(MonotonicTimestamp firstDown, MonotonicTimestamp secondDown)
    {
        var interval = secondDown - firstDown;
        return interval >= TimeSpan.Zero && interval < DoubleClickTime;
    }

    public bool IsWithinDoubleClickArea(ScreenPoint firstDown, ScreenPoint secondDown) =>
        Math.Abs((long)secondDown.X - firstDown.X) <= DoubleClickWidth / 2
        && Math.Abs((long)secondDown.Y - firstDown.Y) <= DoubleClickHeight / 2;

    public bool FormsDoubleClick(MonotonicTimestamp firstDownTime, ScreenPoint firstDown, MonotonicTimestamp secondDownTime, ScreenPoint secondDown) =>
        IsWithinDoubleClickTime(firstDownTime, secondDownTime) && IsWithinDoubleClickArea(firstDown, secondDown);

    public bool ExceedsDragArea(ScreenPoint down, ScreenPoint current) =>
        Math.Abs((long)current.X - down.X) > DragWidth || Math.Abs((long)current.Y - down.Y) > DragHeight;
}
