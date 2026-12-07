using System.Windows;
using System.Windows.Input;
using MouseAssist.Core.Input;
using CoreMouseButton = MouseAssist.Core.Input.MouseButton;
using WpfMouseButton = System.Windows.Input.MouseButton;

namespace MouseAssist.App.Input;

/// <summary>Gemeinsame Übersetzung von WPF-Mausereignissen in Core-Typen.</summary>
internal static class WpfMouseInput
{
    /// <summary>Position in physischen Bildschirmpixeln (PointToScreen rechnet die DPI-Skalierung heraus).</summary>
    public static ScreenPoint ToScreen(UIElement element, MouseEventArgs e)
    {
        var p = element.PointToScreen(e.GetPosition(element));
        return new ScreenPoint((int)Math.Round(p.X), (int)Math.Round(p.Y));
    }

    /// <summary>Touch und Stift erzeugen zusätzlich Mausereignisse; im MVP nicht unterstützt und daher ignoriert.</summary>
    public static bool IsFromStylusOrTouch(MouseEventArgs e) => e.StylusDevice is not null;

    public static bool AllButtonsReleased(MouseEventArgs e) =>
        e.LeftButton == MouseButtonState.Released
        && e.RightButton == MouseButtonState.Released
        && e.MiddleButton == MouseButtonState.Released
        && e.XButton1 == MouseButtonState.Released
        && e.XButton2 == MouseButtonState.Released;

    public static CoreMouseButton? Map(WpfMouseButton button) => button switch
    {
        WpfMouseButton.Left => CoreMouseButton.Left,
        WpfMouseButton.Right => CoreMouseButton.Right,
        WpfMouseButton.Middle => CoreMouseButton.Middle,
        WpfMouseButton.XButton1 => CoreMouseButton.XButton1,
        WpfMouseButton.XButton2 => CoreMouseButton.XButton2,
        _ => null,
    };
}

/// <summary>Empfänger übersetzter Mausereignisse einer Testfläche.</summary>
internal interface IMouseInputSink
{
    void OnMove(ScreenPoint position);

    void OnButtonDown(CoreMouseButton button, ScreenPoint position);

    void OnButtonUp(CoreMouseButton button, ScreenPoint position);

    void OnWheel(int delta, ScreenPoint position);

    void OnCaptureLost();
}

/// <summary>
/// Verbindet ein UI-Element als Testfläche mit einem <see cref="IMouseInputSink"/>: Ereignisse übersetzen,
/// beim Drücken Mauscapture setzen (Bewegung und Loslassen kommen dann auch außerhalb an) und nach dem
/// Loslassen aller Tasten wieder freigeben.
/// </summary>
internal static class MouseSurface
{
    public static void Attach(UIElement surface, Func<IMouseInputSink?> sink)
    {
        surface.MouseMove += (_, e) =>
        {
            if (!WpfMouseInput.IsFromStylusOrTouch(e))
            {
                sink()?.OnMove(WpfMouseInput.ToScreen(surface, e));
            }
        };

        surface.MouseDown += (_, e) =>
        {
            if (WpfMouseInput.IsFromStylusOrTouch(e) || WpfMouseInput.Map(e.ChangedButton) is not { } button)
            {
                return;
            }

            surface.CaptureMouse();
            sink()?.OnButtonDown(button, WpfMouseInput.ToScreen(surface, e));
            e.Handled = true;
        };

        surface.MouseUp += (_, e) =>
        {
            if (WpfMouseInput.IsFromStylusOrTouch(e) || WpfMouseInput.Map(e.ChangedButton) is not { } button)
            {
                return;
            }

            sink()?.OnButtonUp(button, WpfMouseInput.ToScreen(surface, e));
            e.Handled = true;
            if (WpfMouseInput.AllButtonsReleased(e))
            {
                surface.ReleaseMouseCapture();
            }
        };

        surface.MouseWheel += (_, e) =>
        {
            if (!WpfMouseInput.IsFromStylusOrTouch(e))
            {
                sink()?.OnWheel(e.Delta, WpfMouseInput.ToScreen(surface, e));
                e.Handled = true;
            }
        };

        // Auch nach eigenem ReleaseMouseCapture; dann ist keine Taste gedrückt und der Aufruf wirkungslos.
        surface.LostMouseCapture += (_, _) => sink()?.OnCaptureLost();
    }
}
