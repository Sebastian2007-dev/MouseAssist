using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using MouseAssist.App.Aiming;
using MouseAssist.App.ClickTasks;
using MouseAssist.App.Drag;
using MouseAssist.App.ExplorerTasks;
using MouseAssist.App.Improvements;
using MouseAssist.App.Recording;
using MouseAssist.App.Reporting;
using MouseAssist.App.Shell;
using MouseAssist.App.Theme;
using MouseAssist.Core.Input;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Storage.Settings;
using MouseAssist.Windows.Settings;
using MouseAssist.Windows.Ui;

namespace MouseAssist.App;

public partial class MainWindow : Window
{
    private readonly ThemeManager _theme;

    internal MainWindow(ThemeManager theme, JsonAppSettingsStore store, AppSettings settings)
    {
        InitializeComponent();
        _theme = theme;

        // Bei jedem Teststart neu gelesen; geändert wird nur über MouseSettingsService nach Bestätigung.
        Func<GestureThresholds> thresholds = SystemGestureThresholds.Read;
        var time = TimeProvider.System;

        TestDefinition[] tests =
        [
            new(
                "clicks",
                "Klicken",
                "",
                "Einzelklick, Doppelklick und zwei getrennte Klicks auf Kreise und Ordner.",
                [
                    "Ein blauer Kreis erscheint: einmal anklicken.",
                    "Ein Ordner erscheint: doppelklicken.",
                    "Ein Blatt mit „1“ und „2“ erscheint: zweimal einzeln klicken – mit deutlicher Pause, kein Doppelklick.",
                    "Kein Zeitdruck – klicken Sie so, wie Sie es gewohnt sind.",
                ],
                "ca. 8–10 Minuten",
                new ClickTasksViewModel(time, thresholds)),
            new(
                "drag",
                "Ziehen",
                "",
                "Ein Quadrat mit gedrückter Taste in ein Feld ziehen und loslassen.",
                [
                    "Auf das blaue Quadrat drücken und die Taste gedrückt halten.",
                    "In das grüne Feld ziehen und dort loslassen.",
                ],
                "ca. 3–4 Minuten",
                new DragTasksViewModel(time, thresholds)),
            new(
                "explorer",
                "Dateien",
                "",
                "Öffnen, Verschieben und Umbenennen in einem nachgebauten Explorer – nur Beispieldateien.",
                [
                    "Öffnen: Datei doppelklicken.",
                    "Verschieben: Datei auf einen Ordner ziehen.",
                    "Umbenennen beginnen: einmal anklicken, kurz warten, noch einmal auf den Namen klicken.",
                    "Es werden keine echten Dateien verwendet.",
                ],
                "ca. 4–5 Minuten",
                new ExplorerTasksViewModel(time, thresholds)),
            new(
                "aim",
                "Zielen",
                "",
                "Reaktion und Treffsicherheit: Kreise so schnell und genau wie möglich anklicken.",
                [
                    "Warten, bis ein Kreis erscheint – der Zeitpunkt ist zufällig.",
                    "So schnell und genau wie möglich in den Kreis klicken.",
                    "Gemessen werden Reaktionszeit, Treffer und ob Sie über das Ziel hinausschießen.",
                ],
                "ca. 2–3 Minuten",
                new AimTasksViewModel(time, thresholds)),
        ];

        var report = new ReportViewModel(tests.Select(t => (Trials.IReportSource)t.Runner).ToArray(), () => ReadEnvironment(SystemGestureThresholds.Read()), ChooseExportFolder, time);
        var mouseSettings = new MouseSettingsService(new NativeMouseSettings(), MouseSettingsBackupStore.ForCurrentUser());
        DataContext = new ShellViewModel(tests, report, new RecorderViewModel(time), theme, store, settings, mouseSettings, new AgentController(AssistProfileStore.ForCurrentUser()),
            new Profiles.ProfileService(
                Storage.Profiles.UserProfileStore.ForCurrentUser(),
                () => new Storage.Profiles.DeviceContext(MouseAssist.Windows.RawInput.PointingDevices.Hashes(), NativeMouseSettings.PixelsPerUnit),
                time),
            ChooseExportFolder,
            new Support.SupportService(Storage.Support.CrashLog.ForCurrentUser(), () => ReadEnvironment(SystemGestureThresholds.Read()).ToString(), time));

        SourceInitialized += (_, _) => ApplyFrame();
        theme.Changed += (_, _) => ApplyFrame();
    }

    private void ApplyFrame() => WindowFrame.SetDarkTitleBar(new WindowInteropHelper(this).Handle, _theme.IsDark);

    private ReportEnvironment ReadEnvironment(GestureThresholds thresholds)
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
