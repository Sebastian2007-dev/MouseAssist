using System.Collections.ObjectModel;
using System.Windows.Input;
using MouseAssist.App.Infrastructure;
using MouseAssist.App.Recording;
using MouseAssist.App.Reporting;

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

internal sealed class SummaryPage(IReadOnlyList<SummaryEntry> entries, ReportViewModel report, ICommand home, ICommand advanced) : PageViewModel
{
    public IReadOnlyList<SummaryEntry> Entries => entries;

    public ReportViewModel Report => report;

    public ICommand HomeCommand => home;

    public ICommand AdvancedCommand => advanced;
}

internal sealed class HomePage(IReadOnlyList<SummaryEntry> tests, ICommand startGuided, ICommand startTest, ICommand advanced, ICommand intro) : PageViewModel
{
    public IReadOnlyList<SummaryEntry> Tests => tests;

    public bool HasAnyResult => tests.Any(t => t.Result.HasData);

    public ICommand StartGuidedCommand => startGuided;

    /// <summary>Parameter: <see cref="TestDefinition"/>.</summary>
    public ICommand StartTestCommand => startTest;

    public ICommand AdvancedCommand => advanced;

    public ICommand IntroCommand => intro;
}

internal sealed class AdvancedPage(ReportViewModel report, RecorderViewModel recorder, ICommand back) : PageViewModel
{
    public ReportViewModel Report => report;

    public RecorderViewModel Recorder => recorder;

    public ICommand BackCommand => back;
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
