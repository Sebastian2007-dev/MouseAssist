using System.Globalization;
using MouseAssist.App.Improvements;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Recording;
using MouseAssist.App.Reporting;
using MouseAssist.App.Theme;
using MouseAssist.Core.Assist;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Recommendations;
using MouseAssist.Storage.Settings;
using MouseAssist.Windows.Settings;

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
    private readonly RawInput.RawInputViewModel _rawInput = new(TimeProvider.System);
    private readonly ThemeManager _theme;
    private readonly JsonAppSettingsStore _store;
    private readonly MouseSettingsService _mouseSettings;
    private readonly AgentController _agent;
    private readonly Profiles.ProfileService _profiles;
    private readonly Func<string?> _chooseFolder;
    private readonly Support.SupportService _support;
    private string _homeStatus = string.Empty;

    /// <summary>Stellt nach einem abgebrochenen A/B-Vergleich den Stand B (aktuell) wieder her.</summary>
    private Action? _abRestore;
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
        MouseSettingsService mouseSettings,
        AgentController agent,
        Profiles.ProfileService profiles,
        Func<string?> chooseFolder,
        Support.SupportService support)
    {
        _support = support;
        _profiles = profiles;
        _chooseFolder = chooseFolder;
        _tests = tests;
        _report = report;
        _recorder = recorder;
        _theme = theme;
        _store = store;
        _settings = settings;
        _mouseSettings = mouseSettings;
        _agent = agent;

        // Bestätigte Anpassung ohne laufenden Dienst (z. B. Autostart deaktiviert): beim Öffnen des Hubs starten.
        if (agent.Profile.IsActive)
        {
            agent.EnsureRunning();
        }

        Steps = [new StepItem("Start"), .. tests.Select(t => new StepItem(t.Title)), new StepItem("Ergebnis")];
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        HomeCommand = new RelayCommand(GoHome, () => CurrentPage.AllowsHome);
        FeedbackCommand = new RelayCommand(() => ShowFeedback(Support.FeedbackKind.Idea), () => CurrentPage.AllowsHome);
        theme.Changed += (_, _) => OnPropertyChanged(nameof(ThemeIcon));

        foreach (var test in tests)
        {
            test.Runner.ResultsChanged += (_, _) =>
            {
                // Letzte Messung je Test im Profil (ohne Rohereignisse), damit sie einen Neustart übersteht.
                _profiles.RecordSession(test.Key, test.Runner.CreateSessionReport());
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

    /// <summary>Rückmeldung, Fehler oder Ergebnisse an den Entwickler (V01).</summary>
    public RelayCommand FeedbackCommand { get; }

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
                FeedbackCommand.RaiseCanExecuteChanged();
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

        flow.Add((
            () => new SummaryPage(
                SummaryEntries(),
                _report,
                new RelayCommand(() => { CompleteIntro(); GoHome(); }),
                new RelayCommand(ShowAdvanced),
                new RelayCommand(() => { CompleteIntro(); ShowImprovements(); }),
                new RelayCommand(() => { CompleteIntro(); ShowFeedback(Support.FeedbackKind.Results); })),
            _tests.Count + 1));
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
                TestResults.Build(test.Key, test.Runner.CreateSessionReport(), test.Runner.Thresholds),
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
        FinishAb();
        _flow = [];
        IsGuided = false;
        Steps.Mark(-1);
        CurrentPage = new HomePage(
            SummaryEntries(),
            new RelayCommand(() => StartGuided(withIntro: false)),
            new RelayCommand<TestDefinition>(StartSingle),
            new RelayCommand(ShowAdvanced),
            new RelayCommand(() => StartGuided(withIntro: true)),
            new RelayCommand(ShowImprovements),
            new RelayCommand(RestoreAndGoHome),
            _mouseSettings.HasBackup,
            _homeStatus,
            AssistText(),
            new RelayCommand(() =>
            {
                _agent.TurnOff();
                _profiles.AddHistory("Anpassung ausgeschaltet", ["Individuelle Mausanpassung aus, Autostart entfernt"], []);
                _homeStatus = "Die individuelle Mausanpassung ist ausgeschaltet.";
                GoHome();
            }),
            new RelayCommand(StartAbComparison),
            AbTests().Count > 0,
            _profiles.CheckDevice(),
            new RelayCommand(() => StartGuided(withIntro: false)),
            new RelayCommand(() => { _profiles.AdoptCurrentDevice(); _homeStatus = "Das aktuelle Gerät wurde übernommen."; GoHome(); }),
            new RelayCommand(ShowProfile),
            _support.HasNewCrash,
            new RelayCommand(() => ShowFeedback(Support.FeedbackKind.Crash)),
            new RelayCommand(() => { _support.DismissCrashes(); GoHome(); }));
        _homeStatus = string.Empty;
    }

    private IReadOnlyList<string> AbTests() => AbPlan.Tests(_mouseSettings.Original, _mouseSettings.Read(), _agent.Profile);

    private void FinishAb()
    {
        var restore = _abRestore;
        _abRestore = null;
        restore?.Invoke();
    }

    /// <summary>
    /// A/B-Vergleich (A07): betroffene Tests in zwei Blöcken, A = Originalwerte ohne Dienst, B = aktueller Stand,
    /// Reihenfolge abwechselnd. Gewechselt wird beim Einstieg in jeden Block; Ergebnisse werden je Block festgehalten,
    /// weil jeder Test nur seine letzte Sitzung behält. Abbruch stellt B wieder her.
    /// </summary>
    private void StartAbComparison()
    {
        var keys = AbTests();
        var tests = _tests.Where(t => keys.Contains(t.Key)).ToArray();
        if (tests.Length == 0)
        {
            return;
        }

        var currentSettings = _mouseSettings.Read();
        var original = _mouseSettings.Original;
        var profile = _agent.Profile;
        var aFirst = AbPlan.AFirst(Environment.TickCount);
        var results = new Dictionary<(string Test, bool A), TestResult>();
        string? switchError = null;

        void SwitchTo(bool a)
        {
            switchError = null;
            if (original is not null)
            {
                switchError = _mouseSettings.SwitchTo(a ? original : currentSettings);
            }

            if (profile.IsActive)
            {
                switchError ??= _agent.Activate(a ? profile with { Enabled = false } : profile);
            }
        }

        _abRestore = () => SwitchTo(false);
        var flow = new List<(Func<PageViewModel>, int)>();
        bool[] blocks = aFirst ? [true, false] : [false, true];
        foreach (var (a, block) in blocks.Select((a, i) => (a, i + 1)))
        {
            for (var i = 0; i < tests.Length; i++)
            {
                var test = tests[i];
                var first = i == 0;
                var label = a ? "ohne Anpassung (A)" : "mit Anpassung (B)";
                var position = string.Format(CultureInfo.CurrentCulture, "Block {0} von 2: {1} – Test {2} von {3}", block, label, i + 1, tests.Length);
                var last = block == 2 && i == tests.Length - 1;
                var nextLabel = last ? "Zum Vergleich" : i == tests.Length - 1 ? "Weiter zu Block 2" : "Weiter zum nächsten Test";
                var condition = a;
                flow.Add((() =>
                {
                    if (first)
                    {
                        SwitchTo(condition);
                    }

                    var intro = new TestIntroPage(test, switchError is null ? position : position + " – " + switchError, new RelayCommand(StartRun), new RelayCommand(() => SkipToAfterTest(test)));
                    return intro;
                }, 0));
                flow.Add((() => new TestRunPage(test), 0));
                flow.Add((() =>
                {
                    var result = TestResults.Build(test.Key, test.Runner.CreateSessionReport(), test.Runner.Thresholds);
                    results[(test.Key, condition)] = result;
                    return new TestResultPage(test, result, nextLabel, new RelayCommand(NextOrHome), new RelayCommand(RepeatTest));
                }, 0));
            }
        }

        flow.Add((() =>
        {
            FinishAb();
            var none = TestResults.Build(string.Empty, null, tests[0].Runner.Thresholds);
            var entries = tests.Select(t => new ComparisonEntry(
                t, results.GetValueOrDefault((t.Key, true), none), results.GetValueOrDefault((t.Key, false), none), "Ohne (A):", "Mit (B):")).ToArray();
            var changes = new List<string> { aFirst ? "Reihenfolge: erst ohne (A), dann mit Anpassung (B)" : "Reihenfolge: erst mit Anpassung (B), dann ohne (A)" };
            changes.AddRange(DescribeChanges(original, currentSettings, profile));
            _profiles.AddHistory("A/B-Vergleich", changes, entries.Select(e => new Storage.Profiles.GradeChange(e.Test.Key, e.Before.Grade?.Value, e.After.Grade?.Value)));
            var logged = AbLogStore.Default.Append(entries.Select(e => new AbLogEntry(
                DateTimeOffset.Now, aFirst ? "AB" : "BA", e.Test.Key, e.Before.Grade?.Value, e.After.Grade?.Value, string.Join("; ", changes.Skip(1)))));
            changes.Add(logged ? "Mitgeschrieben in " + AbLogStore.Default.FilePath : "Konnte nicht mitgeschrieben werden.");
            return new ComparisonPage(entries, changes, new RelayCommand(() => Keep(profile.IsActive)), new RelayCommand(RestoreAndGoHome), new RelayCommand(ShowImprovements))
            {
                Title = "Ohne und mit Anpassung",
            };
        }, 0));
        Run(flow, guided: false);
    }

    private static IEnumerable<string> DescribeChanges(Core.Settings.MouseSettings? original, Core.Settings.MouseSettings current, AssistProfile profile)
    {
        if (original is not null && original != current)
        {
            yield return string.Format(
                CultureInfo.CurrentCulture,
                "Windows: Doppelklickzeit {0} → {1} ms, Doppelklick-Bereich {2} → {3}, Ziehen ab {4} → {5}, Geschwindigkeit {6} → {7}, Beschleunigung {8} → {9}",
                original.DoubleClickTimeMs, current.DoubleClickTimeMs, original.DoubleClickWidth, current.DoubleClickWidth, original.DragWidth, current.DragWidth,
                original.PointerSpeed, current.PointerSpeed, original.EnhancePointerPrecision ? "an" : "aus", current.EnhancePointerPrecision ? "an" : "aus");
        }

        if (profile.IsActive)
        {
            yield return "Individuelle Anpassung: " + Describe(profile);
        }
    }

    /// <summary>Kurzbeschreibung der individuellen Anpassung für die Startseite; leer, wenn aus.</summary>
    private string AssistText()
    {
        var profile = _agent.Profile;
        if (!profile.IsActive)
        {
            return string.Empty;
        }

        var status = _agent.Status;
        var state = !_agent.IsRunning
            ? "Hintergrunddienst läuft nicht"
            : status?.Message ?? "Hintergrunddienst läuft";
        return string.Format(CultureInfo.CurrentCulture, "{0} · {1}. Notaus/Pause: Strg+Alt+Umschalt+M{2}", Describe(profile), state, _agent.IsAutostartEnabled ? " · startet mit Windows" : string.Empty);
    }

    private static string Describe(AssistProfile profile)
    {
        var parts = new List<string>();
        var g = profile.Gain;
        foreach (var (name, value) in new[] { ("rechts", g.Right), ("links", g.Left), ("oben", g.Up), ("unten", g.Down) })
        {
            if (value != 1)
            {
                parts.Add(string.Format(CultureInfo.CurrentCulture, "nach {0} ×{1:0.00}", name, value));
            }
        }

        if (profile.Brake is { } brake)
        {
            parts.Add(string.Format(CultureInfo.CurrentCulture, "Präzisionsbremse unter {0:0} px/s", brake.SlowSpeed));
        }

        if (profile.Rotation != 0)
        {
            parts.Add(string.Format(CultureInfo.CurrentCulture, "Drehausgleich {0:0.#}°", profile.Rotation));
        }

        if (profile.Click is { } click)
        {
            parts.Add(string.Format(CultureInfo.CurrentCulture, "Klicks ruhig halten ({0} px, {1} ms{2})", click.Radius, click.HoldMs,
                click.ReleaseHoldMs > 0 ? string.Format(CultureInfo.CurrentCulture, ", nach dem Loslassen {0} ms", click.ReleaseHoldMs) : string.Empty));
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// Nachrechnung eines Bausteins mit den aufgezeichneten Versuchen (A11). Nur ohne aktive Anpassung – sonst
    /// enthielten die Aufzeichnungen deren Wirkung schon.
    /// </summary>
    private PredictionLine[] Predict(AssistCandidate candidate)
    {
        if (_agent.Profile.IsActive)
        {
            return [];
        }

        var profile = candidate.ApplyTo(AssistProfile.Off with { Enabled = true });
        var lines = _tests
            .Where(t => candidate.RecheckTests.Contains(t.Key))
            .Select(t => (Measured: t.Runner.CreateSessionReport()?.Trials, Replayed: t.Runner.PredictSessionReport(profile)?.Trials, t.Key))
            .Where(x => x.Measured is { Count: > 0 } && x.Replayed is not null)
            .Select(x => OfflinePrediction.Describe(x.Key, x.Measured!, x.Replayed!))
            .OfType<PredictionLine>()
            .ToArray();
        return lines;
    }

    /// <summary>Vorschläge aus allen bisherigen Ergebnissen; ohne Bestätigung wird nichts geändert.</summary>
    private void ShowImprovements() => ShowImprovements([], [], string.Empty);

    /// <param name="exclude">In dieser Runde nicht erneut vorschlagen (eben zurückgenommen).</param>
    private void ShowImprovements(HashSet<MouseSettingKind> exclude, HashSet<AssistCandidateKind> excludeAssist, string status)
    {
        _flow = [];
        IsGuided = false;
        Steps.Mark(-1);
        var rows = _tests.SelectMany(t => Report(t)?.Trials ?? []).ToArray();
        var result = SettingsRecommender.Recommend(rows, _mouseSettings.Read(), NativeMouseSettings.PixelsPerUnit);
        result = result with { Recommendations = result.Recommendations.Where(r => !exclude.Contains(r.Kind)).ToArray() };
        var assist = AssistRecommender.Recommend(rows).Where(a => !excludeAssist.Contains(a.Kind)).ToArray();
        ImprovementsPage? page = null;
        page = new ImprovementsPage(
            result,
            assist,
            _mouseSettings.HasBackup,
            (selected, selectedAssist) => ApplyAndRecheck(selected, selectedAssist, page!),
            new RelayCommand(RestoreAndGoHome),
            new RelayCommand(GoHome))
        {
            StatusText = status,
        };
        foreach (var item in page.AssistItems)
        {
            var lines = Predict(item.Candidate);
            if (lines.Length == 0)
            {
                continue;
            }

            var worseOnly = lines.Any(OfflinePrediction.IsWorse) && !lines.Any(OfflinePrediction.IsBetter);
            item.Prediction = "Nachgerechnet mit Ihren Versuchen (ohne Gewöhnung, nur eine Schätzung): "
                + string.Join(" · ", lines.Select(l => l.Text))
                + (worseOnly ? ". Danach eher schlechter – deshalb nicht vorausgewählt." : string.Empty);
            if (worseOnly)
            {
                item.IsSelected = false;
            }
        }

        CurrentPage = page;
    }

    /// <summary>Ausgewählte Vorschläge anwenden, betroffene Tests wiederholen, danach vergleichen.</summary>
    private void ApplyAndRecheck(IReadOnlyList<SettingRecommendation> selected, IReadOnlyList<AssistCandidate> selectedAssist, ImprovementsPage page)
    {
        var current = _mouseSettings.Read();
        var previousProfile = _agent.Profile;
        var affectedKeys = selected.SelectMany(r => r.RecheckTests).Concat(selectedAssist.SelectMany(a => a.RecheckTests)).ToHashSet();
        var affected = _tests.Where(t => affectedKeys.Contains(t.Key)).ToArray();
        var before = affected.ToDictionary(t => t, t => TestResults.Build(t.Key, Report(t), t.Runner.Thresholds));

        if (selected.Count > 0 && _mouseSettings.Apply(selected.Aggregate(current, (settings, r) => r.ApplyTo(settings))) is { } error)
        {
            page.StatusText = error;
            return;
        }

        if (selectedAssist.Count > 0)
        {
            var baseProfile = previousProfile.IsActive ? previousProfile : AssistProfile.Off;
            var profile = selectedAssist.Aggregate(baseProfile with { Enabled = true }, (p, a) => a.ApplyTo(p));
            if (_agent.Activate(profile) is { } agentError)
            {
                _mouseSettings.RevertTo(current);
                page.StatusText = agentError;
                return;
            }
        }

        var changes = selected.Select(r => string.Format(CultureInfo.CurrentCulture, "{0}: {1} → {2}", r.Title, r.CurrentText, r.ProposedText))
            .Concat(selectedAssist.Select(a => string.Format(CultureInfo.CurrentCulture, "{0}: {1}", a.Title, a.ValueText)))
            .ToArray();
        var flow = new List<(Func<PageViewModel>, int)>();
        for (var i = 0; i < affected.Length; i++)
        {
            var test = affected[i];
            var position = string.Format(CultureInfo.CurrentCulture, "Nachtest {0} von {1} – mit den neuen Einstellungen", i + 1, affected.Length);
            var nextLabel = i < affected.Length - 1 ? "Weiter zum nächsten Nachtest" : "Zum Vergleich";
            AddTestPages(flow, test, position, nextLabel, step: 0, skipTo: () => SkipToAfterTest(test));
        }

        flow.Add((
            () =>
            {
                var entries = affected.Select(t => new ComparisonEntry(t, before[t], TestResults.Build(t.Key, t.Runner.CreateSessionReport(), t.Runner.Thresholds))).ToArray();
                _profiles.AddHistory("Übernommen und nachgetestet", changes, entries.Select(e => new Storage.Profiles.GradeChange(e.Test.Key, e.Before.Grade?.Value, e.After.Grade?.Value)));
                return new ComparisonPage(
                entries,
                changes,
                new RelayCommand(() => Keep(selectedAssist.Count > 0)),
                new RelayCommand(RestoreAndGoHome),
                new RelayCommand(() => AdjustAgain(current, previousProfile, selected, selectedAssist)));
            },
            0));
        Run(flow, guided: false);
    }

    /// <summary>Behalten: Bei individueller Anpassung startet der Dienst künftig mit Windows.</summary>
    private void Keep(bool withAssist)
    {
        _profiles.AddHistory("Behalten", [withAssist ? "Einstellungen behalten, Hintergrunddienst startet mit Windows" : "Einstellungen behalten"], []);
        if (withAssist)
        {
            _agent.SetAutostart(true);
        }

        _homeStatus = withAssist
            ? "Die Anpassung ist aktiv und startet künftig mit Windows. Ausschalten jederzeit auf der Startseite, Notaus/Pause mit Strg+Alt+Umschalt+M."
            : "Die neuen Einstellungen sind aktiv. Sie können sie auf der Startseite jederzeit zurücksetzen.";
        GoHome();
    }

    /// <summary>
    /// Nächste Runde: Bei Verschlechterung wird die letzte Runde zurückgenommen und ihre Vorschläge ausgelassen; sonst
    /// wird mit den neuen Ergebnissen (Nachtest ersetzt die alten Daten dieses Tests) neu vorgeschlagen.
    /// </summary>
    private void AdjustAgain(Core.Settings.MouseSettings previous, AssistProfile previousProfile, IReadOnlyList<SettingRecommendation> tried, IReadOnlyList<AssistCandidate> triedAssist)
    {
        if (CurrentPage is ComparisonPage { AnyWorse: true })
        {
            var error = _mouseSettings.RevertTo(previous);
            _profiles.AddHistory("Zurückgenommen", ["Letzte Änderung nach schlechterem Nachtest zurückgenommen"], []);
            if (triedAssist.Count > 0)
            {
                if (previousProfile.IsActive)
                {
                    _agent.Activate(previousProfile);
                }
                else
                {
                    _agent.TurnOff();
                }
            }

            ShowImprovements(
                tried.Select(r => r.Kind).ToHashSet(),
                triedAssist.Select(a => a.Kind).ToHashSet(),
                error ?? "Die letzte Änderung wurde zurückgenommen. Hinweis: Die Ergebnisse der Nachtests stammen noch von der zurückgenommenen Einstellung.");
            return;
        }

        ShowImprovements();
    }

    /// <summary>Alles zurück: Windows-Originalwerte und individuelle Anpassung aus.</summary>
    private void RestoreAndGoHome()
    {
        _abRestore = null;
        _profiles.AddHistory("Zurückgesetzt", ["Ursprüngliche Windows-Einstellungen wiederhergestellt, individuelle Anpassung aus"], []);
        var assistWasOn = _agent.Profile.IsActive || _agent.IsRunning;
        _agent.TurnOff();
        _homeStatus = _mouseSettings.HasBackup
            ? _mouseSettings.Restore() ?? "Die ursprünglichen Windows-Einstellungen sind wiederhergestellt" + (assistWasOn ? ", die individuelle Anpassung ist aus." : ".")
            : assistWasOn ? "Die individuelle Anpassung ist ausgeschaltet." : "Es war nichts geändert.";
        GoHome();
    }

    private void ShowAdvanced()
    {
        _flow = [];
        IsGuided = false;
        _report.Refresh();
        CurrentPage = new AdvancedPage(_report, _recorder, _rawInput, new RelayCommand(GoHome));
    }

    private List<SummaryEntry> SummaryEntries() =>
        _tests.Select(t => new SummaryEntry(t, TestResults.Build(t.Key, Report(t), t.Runner.Thresholds))).ToList();

    /// <summary>Messung dieser App-Sitzung, sonst die im Profil gespeicherte letzte Messung (P02).</summary>
    private Diagnostics.Reporting.SessionReport? Report(TestDefinition test) =>
        test.Runner.CreateSessionReport() is { Trials.Count: > 0 } live ? live : _profiles.Session(test.Key);

    private void ShowProfile()
    {
        _flow = [];
        IsGuided = false;
        Steps.Mark(-1);
        var p = _profiles.Profile;
        var c = CultureInfo.CurrentCulture;
        var summary = string.Format(c, "Angelegt am {0:d}, zuletzt geändert {1:g}.", p.Created, p.Updated)
            + (p.Device is { } d ? string.Format(c, " Letzte Messung mit {0} Zeigegerät(en) bei {1:P0} Bildschirmskalierung.", d.Devices.Count, d.DpiScale) : " Noch keine Messung gespeichert.")
            + " Gespeichert nur auf diesem Rechner: " + _profiles.FilePath
            + (_profiles.LoadState == Storage.Profiles.ProfileLoadState.NewerVersion ? " – von einer neueren Version angelegt, wird nicht verändert." : string.Empty);
        var measurements = _tests
            .Select(t => (t, Recorded: _profiles.Recorded(t.Key), Result: TestResults.Build(t.Key, _profiles.Session(t.Key), t.Runner.Thresholds)))
            .Where(x => x.Recorded is not null)
            .Select(x => string.Format(c, "{0}: Note {1} – gemessen {2:g}", x.t.Title, x.Result.GradeText, x.Recorded))
            .ToArray();
        string TestName(string key) => _tests.FirstOrDefault(t => t.Key == key)?.Title ?? key;
        var history = p.History.Reverse().Select(e => new HistoryLine(
            string.Format(c, "{0:g} – {1}", e.Date, e.Kind),
            [.. e.Changes, .. e.Grades.Select(g => string.Format(c, "{0}: {1} → {2}", TestName(g.Test), g.Before?.ToString("0.0", c) ?? "–", g.After?.ToString("0.0", c) ?? "–"))])).ToArray();
        ProfilePage? page = null;
        page = new ProfilePage(
            summary,
            measurements,
            history,
            new RelayCommand(() =>
            {
                if (_chooseFolder() is { } folder)
                {
                    var path = Profiles.ProfileReportFile.Write(folder, Storage.Profiles.ProfileReport.Markdown(_profiles.Profile, TestName));
                    page!.StatusText = path is null ? "Der Bericht konnte nicht gespeichert werden." : "Gespeichert: " + path;
                }
            }),
            ResetAll,
            new RelayCommand(GoHome),
            new RelayCommand(() => ShowFeedback(Support.FeedbackKind.Results)));
        CurrentPage = page;
    }

    /// <summary>
    /// Alles zurücksetzen (P01): Windows-Originalwerte, Anpassung und Autostart aus, Messungen, Verlauf und A/B-Protokoll
    /// löschen. Oberflächeneinstellungen (Theme, Einführung) bleiben.
    /// </summary>
    private void ResetAll()
    {
        _abRestore = null;
        _agent.TurnOff();
        var error = _mouseSettings.HasBackup ? _mouseSettings.Restore() : null;
        foreach (var test in _tests)
        {
            test.Runner.ClearResults();
        }

        var deleted = _profiles.Reset() & AbLogStore.Default.Delete();
        _homeStatus = error ?? (deleted
            ? "Alles zurückgesetzt: ursprüngliche Windows-Einstellungen, Anpassung aus, Messungen und Verlauf gelöscht."
            : "Zurückgesetzt, aber gespeicherte Daten konnten nicht vollständig gelöscht werden.");
        GoHome();
    }

    private void ShowFeedback(Support.FeedbackKind kind)
    {
        FinishAb();
        _flow = [];
        IsGuided = false;
        Steps.Mark(-1);
        CurrentPage = new FeedbackPage(_support, kind, new RelayCommand(GoHome));
    }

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
