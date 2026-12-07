using System.Windows;
using System.Windows.Input;
using MouseAssist.App.Recording;
using MouseAssist.Core.Input;
using CoreMouseButton = MouseAssist.Core.Input.MouseButton;
using WpfMouseButton = System.Windows.Input.MouseButton;

namespace MouseAssist.App;

/// <summary>
/// Übersetzt WPF-Mausereignisse der Testfläche in Aufrufe des ViewModels. Nur View-Logik:
/// Koordinatenumrechnung, Mauscapture und Ausfiltern von Touch/Stift (im MVP nicht unterstützt).
/// </summary>
public partial class MainWindow : Window
{
    private readonly RecorderViewModel _viewModel = new(TimeProvider.System);

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void TestSurface_MouseMove(object sender, MouseEventArgs e)
    {
        if (IsFromStylusOrTouch(e))
        {
            return;
        }

        _viewModel.OnMove(ToScreen(e));
    }

    private void TestSurface_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (IsFromStylusOrTouch(e) || Map(e.ChangedButton) is not { } button)
        {
            return;
        }

        // Capture, damit Bewegung und Loslassen auch außerhalb der Fläche ankommen (Drift, Drag).
        TestSurface.CaptureMouse();
        _viewModel.OnButtonDown(button, ToScreen(e));
        e.Handled = true;
    }

    private void TestSurface_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (IsFromStylusOrTouch(e) || Map(e.ChangedButton) is not { } button)
        {
            return;
        }

        _viewModel.OnButtonUp(button, ToScreen(e));
        e.Handled = true;

        if (AllButtonsReleased(e))
        {
            TestSurface.ReleaseMouseCapture();
        }
    }

    private void TestSurface_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (IsFromStylusOrTouch(e))
        {
            return;
        }

        _viewModel.OnWheel(e.Delta, ToScreen(e));
        e.Handled = true;
    }

    // Auch nach eigenem ReleaseMouseCapture; dann ist keine Taste gedrückt und der Aufruf wirkungslos.
    private void TestSurface_LostMouseCapture(object sender, MouseEventArgs e) => _viewModel.OnCaptureLost();

    /// <summary>Position in physischen Bildschirmpixeln (PointToScreen rechnet DPI-Skalierung heraus).</summary>
    private ScreenPoint ToScreen(MouseEventArgs e)
    {
        var p = TestSurface.PointToScreen(e.GetPosition(TestSurface));
        return new ScreenPoint((int)Math.Round(p.X), (int)Math.Round(p.Y));
    }

    private static bool IsFromStylusOrTouch(MouseEventArgs e) => e.StylusDevice is not null;

    private static bool AllButtonsReleased(MouseEventArgs e) =>
        e.LeftButton == MouseButtonState.Released
        && e.RightButton == MouseButtonState.Released
        && e.MiddleButton == MouseButtonState.Released
        && e.XButton1 == MouseButtonState.Released
        && e.XButton2 == MouseButtonState.Released;

    private static CoreMouseButton? Map(WpfMouseButton button) => button switch
    {
        WpfMouseButton.Left => CoreMouseButton.Left,
        WpfMouseButton.Right => CoreMouseButton.Right,
        WpfMouseButton.Middle => CoreMouseButton.Middle,
        WpfMouseButton.XButton1 => CoreMouseButton.XButton1,
        WpfMouseButton.XButton2 => CoreMouseButton.XButton2,
        _ => null,
    };
}
