using System.Collections.ObjectModel;
using System.Windows.Input;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Recording;
using MouseAssist.App.Reporting;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Recommendations;

namespace MouseAssist.App.Shell;

/// <summary>Seiten des Ablaufs. Darstellung je Typ in PageTemplates.xaml; Navigation über <see cref="ShellViewModel"/>.</summary>
internal abstract class PageViewModel : ObservableObject
{
    /// <summary>Während eines laufenden Tests ist die Startseite nicht erreichbar.</summary>
    public virtual bool AllowsHome => true;
}

internal sealed class WelcomePage(ICommand next) : PageViewModel
{
    public ICommand NextCommand => next;
}

internal sealed class HowItWorksPage(IReadOnlyList<TestDefinition> tests, ICommand back, ICommand next) : PageViewModel
{
    public IReadOnlyList<TestOverview> Tests { get; } = tests.Select((t, i) => new TestOverview(i + 1, t)).ToArray();

    public ICommand BackCommand => back;

    public ICommand NextCommand => next;
}

internal sealed record TestOverview(int Number, TestDefinition Test);

internal sealed class TestIntroPage(TestDefinition test, string position, ICommand start, ICommand skip) : PageViewModel
{
    public TestDefinition Test => test;

    /// <summary>z. B. „Test 2 von 4“; leer bei Einzeltest.</summary>
    public string Position => position;

    public ICommand StartCommand => start;

    public ICommand SkipCommand => skip;
}

internal sealed class TestRunPage(TestDefinition test) : PageViewModel
{
    public TestDefinition Test => test;

    /// <summary>Der Aufgabenablauf; seine Ansicht wird per DataTemplate gewählt.</summary>
    public object Runner => test.Runner;

    public override bool AllowsHome => false;
}

internal sealed class TestResultPage(TestDefinition test, TestResult result, string nextLabel, ICommand next, ICommand repeat) : PageViewModel
{
    public TestDefinition Test => test;

    public TestResult Result => result;

    public string NextLabel => nextLabel;

    public ICommand NextCommand => next;

    public ICommand RepeatCommand => repeat;
}

internal sealed record SummaryEntry(TestDefinition Test, TestResult Result);

internal sealed class SummaryPage(IReadOnlyList<SummaryEntry> entries, ReportViewModel report, ICommand home, ICommand advanced, ICommand improve, ICommand share) : PageViewModel
{
    /// <summary>Freiwillig: Ergebnisse an den Entwickler senden (V01).</summary>
    public ICommand ShareCommand => share;

    public IReadOnlyList<SummaryEntry> Entries => entries;

    public string OverallGradeText => TestGrades.Overall(entries.Select(e => e.Result.Grade)) is { } g ? TestResult.FormatGrade(g) : "–";

    public bool HasOverallGrade => entries.Any(e => e.Result.HasGrade);

    public ICommand ImproveCommand => improve;

    public ReportViewModel Report => report;

    public ICommand HomeCommand => home;

    public ICommand AdvancedCommand => advanced;
}

internal sealed class HomePage(
    IReadOnlyList<SummaryEntry> tests,
    ICommand startGuided,
    ICommand startTest,
    ICommand advanced,
    ICommand intro,
    ICommand improve,
    ICommand restore,
    bool settingsChanged,
    string statusText,
    string assistText,
    ICommand turnOffAssist,
    ICommand abCompare,
    bool canCompare,
    Profiles.DeviceNotice? deviceNotice,
    ICommand retest,
    ICommand adoptDevice,
    ICommand profile,
    bool hasCrash,
    ICommand sendCrash,
    ICommand dismissCrash) : PageViewModel
{
    /// <summary>Beim letzten Mal abgestürzt, Bericht noch nicht gezeigt (V01).</summary>
    public bool HasCrash => hasCrash;

    public ICommand SendCrashCommand => sendCrash;

    public ICommand DismissCrashCommand => dismissCrash;

    /// <summary>Anderes Gerät oder andere Skalierung als bei der letzten Messung (P04).</summary>
    public Profiles.DeviceNotice? DeviceNotice => deviceNotice;

    public bool HasDeviceNotice => deviceNotice is not null;

    public ICommand RetestCommand => retest;

    public ICommand AdoptDeviceCommand => adoptDevice;

    public ICommand ProfileCommand => profile;

    /// <summary>A/B-Vergleich (A07): es gibt eine Änderung, die ohne/mit verglichen werden kann.</summary>
    public bool CanCompare => canCompare;

    public ICommand AbCompareCommand => abCompare;

    public IReadOnlyList<SummaryEntry> Tests => tests;

    public bool HasAnyResult => tests.Any(t => t.Result.HasData);

    public ICommand ImproveCommand => improve;

    public ICommand RestoreCommand => restore;

    /// <summary>MouseAssist hat Windows-Einstellungen geändert (Sicherung vorhanden).</summary>
    public bool SettingsChanged => settingsChanged;

    public string StatusText => statusText;

    public bool HasStatus => statusText.Length > 0;

    /// <summary>Zustand der individuellen Anpassung; leer, wenn aus.</summary>
    public string AssistText => assistText;

    public bool HasAssist => assistText.Length > 0;

    public ICommand TurnOffAssistCommand => turnOffAssist;

    public ICommand StartGuidedCommand => startGuided;

    /// <summary>Parameter: <see cref="TestDefinition"/>.</summary>
    public ICommand StartTestCommand => startTest;

    public ICommand AdvancedCommand => advanced;

    public ICommand IntroCommand => intro;
}

internal sealed class AdvancedPage(ReportViewModel report, RecorderViewModel recorder, RawInput.RawInputViewModel rawInput, ICommand back) : PageViewModel
{
    public RawInput.RawInputViewModel RawInput => rawInput;

    public ReportViewModel Report => report;

    public RecorderViewModel Recorder => recorder;

    public ICommand BackCommand => back;
}

/// <summary>Ein auswählbarer Vorschlag auf der Verbesserungsseite.</summary>
internal sealed class ImprovementItem(SettingRecommendation recommendation, Action selectionChanged) : ObservableObject
{
    private bool _isSelected = true;

    public SettingRecommendation Recommendation => recommendation;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                selectionChanged();
            }
        }
    }
}

/// <summary>Ein auswählbarer Baustein der individuellen Anpassung (Hintergrunddienst).</summary>
internal sealed class AssistItem(AssistCandidate candidate, Action selectionChanged) : ObservableObject
{
    private bool _isSelected = candidate.Preselected;

    public AssistCandidate Candidate => candidate;

    /// <summary>Nachrechnung mit den eigenen Versuchen (A11); null, wenn nicht möglich.</summary>
    public string? Prediction { get; set; }

    public bool HasPrediction => Prediction is not null;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                selectionChanged();
            }
        }
    }
}

/// <summary>
/// Vorschläge aus den Messwerten: Windows-Einstellungen und individuelle Anpassung über den Hintergrunddienst.
/// Nichts wird ohne Bestätigung geändert.
/// </summary>
internal sealed class ImprovementsPage : PageViewModel
{
    private readonly ImprovementItem[] _items;
    private readonly AssistItem[] _assistItems;
    private string _statusText = string.Empty;

    public ImprovementsPage(
        RecommendationResult result,
        IReadOnlyList<AssistCandidate> assist,
        bool settingsChanged,
        Action<IReadOnlyList<SettingRecommendation>, IReadOnlyList<AssistCandidate>> apply,
        ICommand restore,
        ICommand done)
    {
        _items = [];
        _assistItems = [];
        ApplyCommand = new RelayCommand(
            () => apply(_items.Where(i => i.IsSelected).Select(i => i.Recommendation).ToArray(), _assistItems.Where(i => i.IsSelected).Select(i => i.Candidate).ToArray()),
            () => _items.Any(i => i.IsSelected) || _assistItems.Any(i => i.IsSelected));
        _items = result.Recommendations.Select(r => new ImprovementItem(r, ApplyCommand.RaiseCanExecuteChanged)).ToArray();
        _assistItems = assist.Select(a => new AssistItem(a, ApplyCommand.RaiseCanExecuteChanged)).ToArray();
        Notes = result.Notes;
        DirectionalCandidates = result.DirectionalCandidates;
        SettingsChanged = settingsChanged;
        RestoreCommand = restore;
        DoneCommand = done;
    }

    public IReadOnlyList<ImprovementItem> Items => _items;

    public IReadOnlyList<AssistItem> AssistItems => _assistItems;

    public bool HasAssistItems => _assistItems.Length > 0;

    public bool HasItems => Items.Count > 0;

    public bool HasAnyItems => Items.Count > 0 || _assistItems.Length > 0;

    public bool HasNoItems => !HasAnyItems;

    public IReadOnlyList<string> Notes { get; }

    public bool HasNotes => Notes.Count > 0;

    /// <summary>Seitliche Abweichung je Richtung (Drehausgleich, noch nicht umgesetzt).</summary>
    public IReadOnlyList<string> DirectionalCandidates { get; }

    public bool HasDirectional => DirectionalCandidates.Count > 0;

    public bool SettingsChanged { get; }

    public RelayCommand ApplyCommand { get; }

    public ICommand RestoreCommand { get; }

    public ICommand DoneCommand { get; }

    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }
}

/// <summary>Vorher/Nachher je nachgetestetem Test.</summary>
internal sealed record ComparisonEntry(TestDefinition Test, TestResult Before, TestResult After, string BeforeLabel = "Vorher:", string AfterLabel = "Nachher:")
{
    public string Change => Before.Grade is { } b && After.Grade is { } a
        ? (a.Value - b.Value) switch
        {
            < -0.05 => "besser",
            > 0.05 => "schlechter",
            _ => "gleich",
        }
        : string.Empty;

    public bool IsBetter => Change == "besser";

    public bool IsWorse => Change == "schlechter";
}

/// <summary>Ergebnis des Nachtests: behalten, weiter anpassen (bei Verschlechterung erst diese Runde zurücknehmen) oder alles zurücksetzen.</summary>
internal sealed class ComparisonPage(IReadOnlyList<ComparisonEntry> entries, IReadOnlyList<string> changes, ICommand keep, ICommand restore, ICommand adjust) : PageViewModel
{
    public string Title { get; init; } = "Vorher und nachher";

    public IReadOnlyList<ComparisonEntry> Entries => entries;

    public bool AnyWorse => entries.Any(e => e.IsWorse);

    public bool AnyBetter => entries.Any(e => e.IsBetter);

    public string Verdict => AnyWorse
        ? "Mindestens ein Test ist schlechter geworden. Empfehlung: diese Änderung zurücknehmen und anders anpassen."
        : AnyBetter
            ? "Die Änderung hat geholfen. Sie können sie behalten oder mit den neuen Ergebnissen weiter anpassen."
            : "Keine deutliche Änderung. Mit den neuen Ergebnissen kann weiter angepasst werden.";

    public string AdjustLabel => AnyWorse ? "Rückgängig und _anders anpassen" : "_Weiter anpassen";

    public ICommand AdjustCommand => adjust;

    /// <summary>z. B. „Doppelklickzeit: 500 ms → 300 ms“.</summary>
    public IReadOnlyList<string> Changes => changes;

    public ICommand KeepCommand => keep;

    public ICommand RestoreCommand => restore;
}

/// <summary>Punkt in der Schrittanzeige oben.</summary>
internal sealed class StepItem(string label) : ObservableObject
{
    private bool _isDone;
    private bool _isCurrent;

    public string Label => label;

    public bool IsDone { get => _isDone; set => SetProperty(ref _isDone, value); }

    public bool IsCurrent { get => _isCurrent; set => SetProperty(ref _isCurrent, value); }
}

internal sealed class StepCollection : ObservableCollection<StepItem>
{
    public void Mark(int current)
    {
        for (var i = 0; i < Count; i++)
        {
            this[i].IsDone = i < current;
            this[i].IsCurrent = i == current;
        }
    }
}

/// <summary>Eine Zeile im Verlauf der Profilseite.</summary>
internal sealed record HistoryLine(string Header, IReadOnlyList<string> Lines);

/// <summary>
/// Profil (P01, P03): Gerätekontext, letzte Messungen, Verlauf, Vergleichsbericht und vollständiges Zurücksetzen
/// (mit Rückfrage auf derselben Seite).
/// </summary>
internal sealed class ProfilePage(
    string summary,
    IReadOnlyList<string> measurements,
    IReadOnlyList<HistoryLine> history,
    ICommand exportReport,
    Action reset,
    ICommand back,
    ICommand share) : PageViewModel
{
    public ICommand ShareCommand => share;

    private bool _confirming;
    private string _status = string.Empty;

    public string Summary => summary;

    public IReadOnlyList<string> Measurements => measurements;

    public bool HasMeasurements => measurements.Count > 0;

    public IReadOnlyList<HistoryLine> History => history;

    public bool HasHistory => history.Count > 0;

    public bool IsHistoryEmpty => history.Count == 0;

    public ICommand ExportReportCommand => exportReport;

    public ICommand BackCommand => back;

    public bool IsConfirming { get => _confirming; private set { if (SetProperty(ref _confirming, value)) { OnPropertyChanged(nameof(IsNotConfirming)); } } }

    public bool IsNotConfirming => !_confirming;

    public string StatusText { get => _status; set { if (SetProperty(ref _status, value)) { OnPropertyChanged(nameof(HasStatus)); } } }

    public bool HasStatus => _status.Length > 0;

    public ICommand AskResetCommand => new RelayCommand(() => IsConfirming = true);

    public ICommand CancelResetCommand => new RelayCommand(() => IsConfirming = false);

    public ICommand ConfirmResetCommand => new RelayCommand(reset);
}

/// <summary>
/// Rückmeldung an den Entwickler (V01): Art, Nachricht, was beigelegt wird; erst Paket erstellen und ansehen, dann den
/// Versand im Mailprogramm oder Webmail vorbereiten. Ohne hinterlegten Empfänger (Entwickler-Build) nur die Datei.
/// </summary>
internal sealed class FeedbackPage : PageViewModel
{
    private readonly Support.SupportService _support;
    private Support.FeedbackKind _kind;
    private string _message = string.Empty;
    private bool _includeData;
    private bool _includeCrashes;
    private Support.SupportBundle? _bundle;
    private string _status = string.Empty;
    private bool _busy;

    public FeedbackPage(Support.SupportService support, Support.FeedbackKind kind, ICommand back)
    {
        _support = support;
        _kind = kind;
        _includeData = kind != Support.FeedbackKind.Idea;
        _includeCrashes = support.HasCrashReports && kind is Support.FeedbackKind.Bug or Support.FeedbackKind.Crash;
        BackCommand = back;
        CreateCommand = new RelayCommand(Create);
        MailAppCommand = new RelayCommand(MailApp, () => !_busy);
        GmailCommand = new RelayCommand(() => Report(Support.SupportService.OpenGmail(_bundle!), "Gmail"));
        OutlookCommand = new RelayCommand(() => Report(Support.SupportService.OpenOutlook(_bundle!), "Outlook"));
        MailtoCommand = new RelayCommand(() => Report(Support.SupportService.OpenMailto(_bundle!), "Mailprogramm"));
        ShowFileCommand = new RelayCommand(() => Support.SupportService.ShowInExplorer(_bundle!.Path));
        EditCommand = new RelayCommand(() => Bundle = null);
    }

    public ICommand BackCommand { get; }

    public ICommand CreateCommand { get; }

    public RelayCommand MailAppCommand { get; }

    public ICommand GmailCommand { get; }

    public ICommand OutlookCommand { get; }

    public ICommand MailtoCommand { get; }

    public ICommand ShowFileCommand { get; }

    public ICommand EditCommand { get; }

    public bool IsBug { get => _kind == Support.FeedbackKind.Bug; set => SetKind(value, Support.FeedbackKind.Bug); }

    public bool IsIdea { get => _kind == Support.FeedbackKind.Idea; set => SetKind(value, Support.FeedbackKind.Idea); }

    public bool IsResults { get => _kind == Support.FeedbackKind.Results; set => SetKind(value, Support.FeedbackKind.Results); }

    public bool IsCrash { get => _kind == Support.FeedbackKind.Crash; set => SetKind(value, Support.FeedbackKind.Crash); }

    public string Message { get => _message; set => SetProperty(ref _message, value); }

    public bool IncludeData { get => _includeData; set => SetProperty(ref _includeData, value); }

    public bool IncludeCrashes { get => _includeCrashes; set => SetProperty(ref _includeCrashes, value); }

    public bool HasCrashReports => _support.HasCrashReports;

#pragma warning disable CA1822 // Instanz-Eigenschaften für die WPF-Bindung.
    public IReadOnlyList<string> DataDescription => Support.SupportService.DataDescription;

    public bool HasAddress => Support.SupportService.Address is not null;
#pragma warning restore CA1822

    public bool NoAddress => !HasAddress;

    public bool IsEditing => _bundle is null;

    public bool IsReady => _bundle is not null;

    public bool CanMail => IsReady && HasAddress;

    public string BundlePath => _bundle?.Path ?? string.Empty;

    public string BundleContents => _bundle is null ? string.Empty : string.Join(", ", _bundle.Entries);

    public string StatusText { get => _status; private set { if (SetProperty(ref _status, value)) { OnPropertyChanged(nameof(HasStatus)); } } }

    public bool HasStatus => _status.Length > 0;

    private Support.SupportBundle? Bundle
    {
        get => _bundle;
        set
        {
            _bundle = value;
            StatusText = string.Empty;
            OnPropertyChanged(nameof(IsEditing));
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(CanMail));
            OnPropertyChanged(nameof(BundlePath));
            OnPropertyChanged(nameof(BundleContents));
        }
    }

    private void SetKind(bool value, Support.FeedbackKind kind)
    {
        if (!value || _kind == kind)
        {
            return;
        }

        _kind = kind;
        if (kind == Support.FeedbackKind.Results)
        {
            IncludeData = true;
        }

        if (kind == Support.FeedbackKind.Crash && HasCrashReports)
        {
            IncludeCrashes = true;
        }

        OnPropertyChanged(nameof(IsBug));
        OnPropertyChanged(nameof(IsIdea));
        OnPropertyChanged(nameof(IsResults));
        OnPropertyChanged(nameof(IsCrash));
    }

    private void Create()
    {
        try
        {
            Bundle = _support.Create(_kind, _message, _includeData, _includeCrashes && HasCrashReports);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            StatusText = "Die Datei konnte nicht erstellt werden: " + ex.Message;
        }
    }

    private async void MailApp()
    {
        _busy = true;
        MailAppCommand.RaiseCanExecuteChanged();
        StatusText = "Das Mailprogramm wird geöffnet …";
        var result = await Support.SupportService.ComposeInMailApp(_bundle!).ConfigureAwait(true);
        _busy = false;
        MailAppCommand.RaiseCanExecuteChanged();
        StatusText = result switch
        {
            Windows.Support.MailResult.Sent => "Danke! Die Mail wurde an Ihr Mailprogramm übergeben.",
            Windows.Support.MailResult.Cancelled => "Im Mailprogramm abgebrochen – nichts wurde gesendet.",
            _ => "Kein passendes Mailprogramm gefunden. Nutzen Sie Gmail oder Outlook im Browser – die Datei ziehen Sie dann aus dem geöffneten Ordner in die Mail.",
        };
    }

    private void Report(bool opened, string where) =>
        StatusText = opened
            ? where + " ist geöffnet. Bitte die Datei aus dem Explorer-Fenster in die Mail ziehen und senden."
            : where + " konnte nicht geöffnet werden.";
}
