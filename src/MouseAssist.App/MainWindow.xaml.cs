using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using MouseAssist.App.ClickTasks;
using MouseAssist.App.Drag;
using MouseAssist.App.ExplorerTasks;
using MouseAssist.App.Recording;
using MouseAssist.App.Reporting;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Windows.Settings;

namespace MouseAssist.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Nur lesend; Windows-Einstellungen werden hier nicht verändert.
        var thresholds = SystemGestureThresholds.Read();

        var clicks = new ClickTasksViewModel(TimeProvider.System, thresholds);
        var drag = new DragTasksViewModel(TimeProvider.System, thresholds);
        var explorer = new ExplorerTasksViewModel(TimeProvider.System, thresholds);
        ClickTasks.DataContext = clicks;
        DragTasks.DataContext = drag;
        ExplorerTasks.DataContext = explorer;
        Report.DataContext = new ReportViewModel([clicks, drag, explorer], () => ReadEnvironment(thresholds), ChooseExportFolder, TimeProvider.System);
        Recorder.DataContext = new RecorderViewModel(TimeProvider.System);
    }

    private ReportEnvironment ReadEnvironment(Core.Input.GestureThresholds thresholds)
    {
        var pointer = SystemPointerInfo.Read();
        return new ReportEnvironment(
            Environment.OSVersion.VersionString,
            thresholds,
            VisualTreeHelper.GetDpi(this).DpiScaleX,
            pointer.MonitorCount,
            pointer.VirtualScreen,
            pointer.PointerSpeed,
            pointer.EnhancePointerPrecision,
            pointer.ButtonsSwapped);
    }

    private string? ChooseExportFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Ordner für den Export wählen" };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }
}
