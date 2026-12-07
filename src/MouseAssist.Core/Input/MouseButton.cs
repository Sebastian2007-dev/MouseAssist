namespace MouseAssist.Core.Input;

/// <summary>Einzelne Maustaste, auf die sich ein Down/Up-Ereignis bezieht.</summary>
public enum MouseButton
{
    None = 0,
    Left,
    Right,
    Middle,
    XButton1,
    XButton2,
}

/// <summary>Menge der gedrückten Maustasten.</summary>
[Flags]
public enum PressedButtons
{
    None = 0,
    Left = 1 << 0,
    Right = 1 << 1,
    Middle = 1 << 2,
    XButton1 = 1 << 3,
    XButton2 = 1 << 4,
}

public static class MouseButtonExtensions
{
    public static PressedButtons ToPressedButtons(this MouseButton button) => button switch
    {
        MouseButton.None => PressedButtons.None,
        MouseButton.Left => PressedButtons.Left,
        MouseButton.Right => PressedButtons.Right,
        MouseButton.Middle => PressedButtons.Middle,
        MouseButton.XButton1 => PressedButtons.XButton1,
        MouseButton.XButton2 => PressedButtons.XButton2,
        _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Unbekannte Maustaste."),
    };

    public static bool Contains(this PressedButtons pressed, MouseButton button)
    {
        var flag = button.ToPressedButtons();
        return flag != PressedButtons.None && (pressed & flag) == flag;
    }
}
