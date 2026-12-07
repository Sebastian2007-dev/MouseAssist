using MouseAssist.App.Infrastructure;
using MouseAssist.App.Recording;
using MouseAssist.App.Reporting;
using MouseAssist.App.Theme;
using MouseAssist.Core.Input;
using MouseAssist.Storage.Settings;

namespace MouseAssist.App.Shell;

/// <summary>
/// Navigation: beim ersten Start geführt (Willkommen → Erklärung → je Test Intro, Test, Kurzauswertung → Gesamtergebnis),
/// danach Startseite mit Einzeltests. Ein Ablauf ist eine Liste von Seitenfabriken, damit Ergebnisseiten erst nach dem
/// Test erzeugt werden.
/// </summary>
internal sealed class ShellViewModel : ObservableObject
{
    private readonly IReadOnlyList<TestDefinition> _tests;
    private readonly ReportViewModel _report;
    private readonly RecorderViewModel _recorder;
    private readonly ThemeManager _theme;
    private readonly JsonAppSettingsStore _store;
    private readonly GestureThresholds _thresholds;
    private AppSettings _settings;
    private List<(Func<PageViewModel> Create, int Step)> _flow = [];
    private int _flowIndex;
    private PageViewModel _currentPage = null!;
    private bool _isGuided;

    public ShellViewModel(
        IReadOnlyList<TestDefinition> tests,
        ReportViewModel report,
        RecorderViewModel recorder,
        ThemeManager theme,
        JsonAppSettingsStore store,
        AppSettings settings,
        GestureThresholds thresholds)
    {
        _tests = tests;
        _report = report;
        _recorder = recorder;
        _theme = theme;
        _store = store;
        _settings = settings;
        _thresholds = thresholds;

        Steps = [new StepItem("Start"), .. tests.Select(t => new StepItem(t.Title)), new StepItem("Ergebnis")];
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        HomeCommand = new RelayCommand(GoHome, () => CurrentPage.AllowsHome);
        theme.Changed += (_, _) => OnPropertyChanged(nameof(ThemeIcon));

        foreach (var test in tests)
        {
            test.Runner.ResultsChanged += (_, _) =>
            {
                if (CurrentPage is TestRunPage run && run.Test == test)
                {
                    Next();
                }
            };
        }

        if (settings.IntroCompleted)
        {
            GoHome();
        }
        else
        {
            StartGuided(withIntro: true);
        }
    }

    public StepCollection Steps { get; }

    public RelayCommand ToggleThemeCommand { get; }

    public RelayCommand HomeCommand { get; }

    /// <summary>Mond im hellen, Sonne im dunklen Theme (zeigt, wohin umgeschaltet wird).</summary>
    public string ThemeIcon => _theme.IsDark ? "" : "";

    public bool IsGuided { get => _isGuided; private set => SetProperty(ref _isGuided, value); }

    public PageViewModel CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (SetProperty(ref _currentPage, value))
            {
                HomeCommand.RaiseCanExecuteChanged();
            }
        }
    }

    private void StartGuided(bool withIntro)
    {
        var flow = new List<(Func<PageViewModel>, int)>();
        if (withIntro)
        {
            flow.Add((() => new WelcomePage(new RelayCommand(Next)), 0));
            flow.Add((() => new HowItWorksPage(_tests, new RelayCommand(Back), new RelayCommand(() => { CompleteIntro(); Next(); })), 0));
        }

        for (var i = 0; i < _tests.Count; i++)
        {
            var test = _tests[i];
            var position = $"Test {i + 1} von {_tests.Count}";
            var nextLabel = i < _tests.Count - 1 ? "Weiter zum nächsten Test" : "Zur Gesamtauswertung";
            AddTestPages(flow, test, position, nextLabel, step: i + 1, skipTo: () => SkipToAfterTest(test));
        }

        flow.Add((() => new SummaryPage(SummaryEntries(), _report, new RelayCommand(() => { CompleteIntro(); GoHome(); }), new RelayCommand(ShowAdvanced)), _tests.Count + 1));
        Run(flow, guided: true);
    }

    private void StartSingle(TestDefinition test)
    {
        var flow = new List<(Func<PageViewModel>, int)>();
        AddTestPages(flow, test, string.Empty, "Zur Startseite", step: 0, skipTo: GoHome);
        Run(flow, guided: false);
    }

    private void AddTestPages(List<(Func<PageViewModel>, int)> flow, TestDefinition test, string position, string nextLabel, int step, Action skipTo)
    {
        flow.Add((() => new TestIntroPage(test, position, new RelayCommand(StartRun), new RelayCommand(skipTo)), step));
        flow.Add((() => new TestRunPage(test), step));
        flow.Add((
            () => new TestResultPage(
                test,
                TestResults.Build(test.Key, test.Runner.CreateSessionReport(), _thresholds),
                nextLabel,
                new RelayCommand(NextOrHome),
                new RelayCommand(RepeatTest)),
            step));
    }

    private void Run(List<(Func<PageViewModel>, int)> flow, bool guided)
    {
        _flow = flow;
        IsGuided = guided;
        _flowIndex = -1;
        Next();
    }

    private void Next()
    {
        if (_flowIndex + 1 >= _flow.Count)
        {
            GoHome();
            return;
        }

        Show(++_flowIndex);
    }

    private void NextOrHome() => Next();

    private void Back()
    {
        if (_flowIndex > 0)
        {
            Show(--_flowIndex);
        }
    }

    private void Show(int index)
    {
        var (create, step) = _flow[index];
        Steps.Mark(step);
        CurrentPage = create();
    }

    /// <summary>Von der Intro-Seite zur Testseite wechseln und den Test anstoßen.</summary>
    private void StartRun()
    {
        if (CurrentPage is TestIntroPage intro)
        {
            Next();
            intro.Test.Runner.RequestStart();
        }
    }

    /// <summary>Von der Ergebnisseite zurück zur Testseite desselben Tests.</summary>
    private void RepeatTest()
    {
        if (CurrentPage is TestResultPage result)
        {
            Show(--_flowIndex);
            result.Test.Runner.RequestStart();
        }
    }

    private void SkipToAfterTest(TestDefinition test)
    {
        // Intro, Test und Ergebnis dieses Tests überspringen.
        _flowIndex += 2;
        Next();
    }

    private void GoHome()
    {
        _flow = [];
        IsGuided = false;
        Steps.Mark(-1);
        CurrentPage = new HomePage(
            SummaryEntries(),
            new RelayCommand(() => StartGuided(withIntro: false)),
            new RelayCommand<TestDefinition>(StartSingle),
            new RelayCommand(ShowAdvanced),
            new RelayCommand(() => StartGuided(withIntro: true)));
    }

    private void ShowAdvanced()
    {
        _flow = [];
        IsGuided = false;
        _report.Refresh();
        CurrentPage = new AdvancedPage(_report, _recorder, new RelayCommand(GoHome));
    }

    private List<SummaryEntry> SummaryEntries() =>
        _tests.Select(t => new SummaryEntry(t, TestResults.Build(t.Key, t.Runner.CreateSessionReport(), _thresholds))).ToList();

    private void CompleteIntro()
    {
        if (!_settings.IntroCompleted)
        {
            _settings = _settings with { IntroCompleted = true };
            _store.Save(_settings);
        }
    }

    private void ToggleTheme()
    {
        _theme.Toggle();
        _settings = _settings with { Theme = _theme.Preference };
        _store.Save(_settings);
    }
}
