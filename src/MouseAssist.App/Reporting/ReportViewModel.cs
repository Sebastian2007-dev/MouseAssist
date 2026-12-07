using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Trials;
using MouseAssist.Diagnostics.Reporting;

namespace MouseAssist.App.Reporting;

/// <summary>
/// Auswertung und Export (D06) sowie Pilotangaben für die Baseline (D07). Exportiert wird nur auf ausdrücklichen
/// Wunsch in einen selbst gewählten Ordner; Rohereignisse nur bei gesetztem Häkchen.
/// </summary>
internal sealed class ReportViewModel : ObservableObject
{
    private readonly IReadOnlyList<IReportSource> _sources;
    private readonly Func<ReportEnvironment> _environment;
    private readonly Func<string?> _chooseFolder;
    private readonly TimeProvider _timeProvider;
    private string _testId = string.Empty;
    private string _condition = "A";
    private string _mouseDevice = string.Empty;
    private string _displaySetup = string.Empty;
    private string _dominantHand = string.Empty;
    private string _reportedDifficulties = string.Empty;
    private string _effort = string.Empty;
    private string _satisfaction = string.Empty;
    private string _notes = string.Empty;
    private bool _includeRawEvents;
    private string _statusText = "Noch keine Aufgaben durchgeführt.";

    public ReportViewModel(IReadOnlyList<IReportSource> sources, Func<ReportEnvironment> environment, Func<string?> chooseFolder, TimeProvider timeProvider)
    {
        _sources = sources;
        _environment = environment;
        _chooseFolder = chooseFolder;
        _timeProvider = timeProvider;
        ExportCommand = new RelayCommand(Export, HasResults);
        foreach (var source in sources)
        {
            source.ResultsChanged += (_, _) => Refresh();
        }
    }

    public RelayCommand ExportCommand { get; }

    public IReadOnlyList<string> RatingOptions { get; } = [string.Empty, "1", "2", "3", "4", "5"];

    public ObservableCollection<string> PreviewLines { get; } = [];

    public string TestId { get => _testId; set => SetProperty(ref _testId, value); }

    public string Condition { get => _condition; set => SetProperty(ref _condition, value); }

    public string MouseDevice { get => _mouseDevice; set => SetProperty(ref _mouseDevice, value); }

    public string DisplaySetup { get => _displaySetup; set => SetProperty(ref _displaySetup, value); }

    public string DominantHand { get => _dominantHand; set => SetProperty(ref _dominantHand, value); }

    public string ReportedDifficulties { get => _reportedDifficulties; set => SetProperty(ref _reportedDifficulties, value); }

    public string Effort { get => _effort; set => SetProperty(ref _effort, value); }

    public string Satisfaction { get => _satisfaction; set => SetProperty(ref _satisfaction, value); }

    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }

    public bool IncludeRawEvents { get => _includeRawEvents; set => SetProperty(ref _includeRawEvents, value); }

    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    public void Refresh()
    {
        var report = CreateReport();
        PreviewLines.Clear();
        foreach (var s in report.Statistics)
        {
            PreviewLines.Add(string.Format(
                CultureInfo.CurrentCulture,
                "{0}: {1} gültige Versuche, {2} Fehler{3}, {4} übersprungen",
                TaskKeys.DisplayName(s.Task),
                s.ValidTrials,
                s.Errors,
                s.ErrorRate is { } rate ? string.Format(CultureInfo.CurrentCulture, " ({0:P0})", rate) : string.Empty,
                s.SkippedTrials));

            foreach (var (metric, d) in s.Metrics)
            {
                PreviewLines.Add(string.Format(
                    CultureInfo.CurrentCulture,
                    "    {0}: Median {1:0.#} · P90 {2:0.#} · P95 {3:0.#} · Max {4:0.#} (n = {5})",
                    MetricKeys.DisplayName(metric),
                    d.Median,
                    d.P90,
                    d.P95,
                    d.Max,
                    d.Count));
            }
        }

        StatusText = report.Sessions.Count == 0
            ? "Noch keine Aufgaben durchgeführt."
            : string.Format(CultureInfo.CurrentCulture, "{0} Aufgabengruppe(n) mit {1} Versuchen (inkl. Übung).", report.Sessions.Count, report.Sessions.Sum(x => x.Trials.Count));
        ExportCommand.RaiseCanExecuteChanged();
    }

    private bool HasResults() => _sources.Any(s => s.CreateSessionReport() is { Trials.Count: > 0 });

    private DiagnosticReport CreateReport()
    {
        var pilot = new PilotInfo
        {
            TestId = TestId.Trim(),
            Condition = Condition.Trim(),
            MouseDevice = MouseDevice.Trim(),
            DisplaySetup = DisplaySetup.Trim(),
            DominantHand = DominantHand.Trim(),
            ReportedDifficulties = ReportedDifficulties.Trim(),
            Effort = int.TryParse(Effort, CultureInfo.InvariantCulture, out var effort) ? effort : null,
            Satisfaction = int.TryParse(Satisfaction, CultureInfo.InvariantCulture, out var satisfaction) ? satisfaction : null,
            Notes = Notes.Trim(),
        };

        var sessions = _sources.Select(s => s.CreateSessionReport()).OfType<SessionReport>().Where(s => s.Trials.Count > 0).ToArray();
        return new DiagnosticReport(_timeProvider.GetLocalNow(), AppVersion(), pilot, _environment(), sessions);
    }

    private void Export()
    {
        var folder = _chooseFolder();
        if (folder is null)
        {
            return;
        }

        var report = CreateReport();
        var baseName = string.Format(
            CultureInfo.InvariantCulture,
            "mouseassist-{0}-{1}-{2:yyyyMMdd-HHmmss}",
            SafeName(report.Pilot.TestId, "ohne-id"),
            SafeName(report.Pilot.Condition, "x"),
            report.CreatedAt);

        try
        {
            var json = Path.Combine(folder, baseName + ".json");
            using (var stream = File.Create(json))
            {
                ReportJsonWriter.Write(report, stream, IncludeRawEvents);
            }

            // BOM, damit Tabellenkalkulationen Umlaute korrekt erkennen.
            using (var writer = new StreamWriter(Path.Combine(folder, baseName + "-versuche.csv"), false, new UTF8Encoding(true)))
            {
                ReportCsvWriter.WriteTrials(report, writer);
            }

            using (var writer = new StreamWriter(Path.Combine(folder, baseName + "-baseline.md"), false, new UTF8Encoding(false)))
            {
                BaselineReportWriter.Write(report, writer);
            }

            StatusText = $"Exportiert nach {folder}: {baseName}.json, -versuche.csv, -baseline.md" +
                (IncludeRawEvents ? " (mit Rohereignissen)." : " (ohne Rohereignisse).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = "Export fehlgeschlagen: " + ex.Message;
        }
    }

    private static string SafeName(string value, string fallback)
    {
        var safe = new string(value.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray()).Trim('_');
        return safe.Length == 0 ? fallback : safe;
    }

    private static string AppVersion() =>
        typeof(ReportViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unbekannt";
}
