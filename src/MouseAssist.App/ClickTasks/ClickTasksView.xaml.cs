using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MouseAssist.App.Input;
using MouseAssist.Core.Input;

namespace MouseAssist.App.ClickTasks;

/// <summary>Ansicht der Klickaufgaben (D04). DataContext: <see cref="ClickTasksViewModel"/>.</summary>
public partial class ClickTasksView : UserControl, ITargetSurface
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public ClickTasksView()
    {
        InitializeComponent();
        MouseSurface.Attach(TaskSurface, () => ViewModel);
        _timer.Tick += (_, _) => ViewModel?.Tick();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
        DataContextChanged += (_, _) =>
        {
            if (ViewModel is { } vm)
            {
                vm.Surface = this;
            }
        };
    }

    public double SurfaceWidth => TaskSurface.ActualWidth;

    public double SurfaceHeight => TaskSurface.ActualHeight;

    private ClickTasksViewModel? ViewModel => DataContext as ClickTasksViewModel;

    ScreenRect ITargetSurface.ToScreen(double left, double top, double size)
    {
        var topLeft = TaskSurface.PointToScreen(new Point(left, top));
        var bottomRight = TaskSurface.PointToScreen(new Point(left + size, top + size));
        return ScreenRect.FromEdges(
            (int)Math.Round(topLeft.X),
            (int)Math.Round(topLeft.Y),
            (int)Math.Round(bottomRight.X),
            (int)Math.Round(bottomRight.Y));
    }
}
