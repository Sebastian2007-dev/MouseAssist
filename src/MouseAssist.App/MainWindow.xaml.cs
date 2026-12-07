using System.Windows;
using MouseAssist.App.ClickTasks;
using MouseAssist.App.Drag;
using MouseAssist.App.ExplorerTasks;
using MouseAssist.App.Recording;
using MouseAssist.Windows.Settings;

namespace MouseAssist.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Nur lesend; Windows-Einstellungen werden hier nicht verändert.
        var thresholds = SystemGestureThresholds.Read();

        ClickTasks.DataContext = new ClickTasksViewModel(TimeProvider.System, thresholds);
        DragTasks.DataContext = new DragTasksViewModel(TimeProvider.System, thresholds);
        ExplorerTasks.DataContext = new ExplorerTasksViewModel(TimeProvider.System, thresholds);
        Recorder.DataContext = new RecorderViewModel(TimeProvider.System);
    }
}
