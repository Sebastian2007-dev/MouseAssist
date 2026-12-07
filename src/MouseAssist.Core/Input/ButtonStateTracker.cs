namespace MouseAssist.Core.Input;

/// <summary>
/// Führt den Tastenstatus aus einzelnen Down/Up-Meldungen konsistent nach.
/// Ein Down für eine bereits gedrückte Taste oder ein Up ohne vorheriges Down wird abgelehnt,
/// damit nachgelagerte Logik nie einen widersprüchlichen Zustand sieht (keine „hängenden“ Tasten).
/// Nicht threadsicher.
/// </summary>
public sealed class ButtonStateTracker
{
    public PressedButtons Current { get; private set; }

    public bool AnyPressed => Current != PressedButtons.None;

    /// <returns>false, wenn die Taste bereits als gedrückt gilt; der Zustand bleibt dann unverändert.</returns>
    public bool TryPress(MouseButton button, out PressedButtons after)
    {
        var flag = RequireButton(button);
        if ((Current & flag) != 0)
        {
            after = Current;
            return false;
        }

        Current |= flag;
        after = Current;
        return true;
    }

    /// <returns>false, wenn die Taste nicht als gedrückt gilt; der Zustand bleibt dann unverändert.</returns>
    public bool TryRelease(MouseButton button, out PressedButtons after)
    {
        var flag = RequireButton(button);
        if ((Current & flag) == 0)
        {
            after = Current;
            return false;
        }

        Current &= ~flag;
        after = Current;
        return true;
    }

    public void Reset() => Current = PressedButtons.None;

    private static PressedButtons RequireButton(MouseButton button)
    {
        if (button == MouseButton.None)
        {
            throw new ArgumentOutOfRangeException(nameof(button), button, "Konkrete Maustaste erforderlich.");
        }

        return button.ToPressedButtons();
    }
}
