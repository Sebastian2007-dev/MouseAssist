using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Diagnostics.Clicks;
using MouseAssist.Diagnostics.Trials;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Trials;

/// <summary>Sitzungsablauf, geprüft am Beispiel der Klickaufgaben.</summary>
public class TrialSessionTests
{
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(600);

    private static ClickTrialSpec Spec(int index, ClickTaskKind kind, bool practice = false) => new(index, kind, practice, 48, 150, 0);

    private static TrialSession<ClickTrialSpec, ScreenRect, ClickTrialEvaluation> StartedSession(params ClickTrialSpec[] plan)
    {
        var session = new TrialSession<ClickTrialSpec, ScreenRect, ClickTrialEvaluation>(plan, new ClickTrialProtocol(Thresholds, Settle));
        session.Start();
        return session;
    }

    private static void Feed<TSpec, TLayout, TEvaluation>(TrialSession<TSpec, TLayout, TEvaluation> session, IEnumerable<InputEvent> events)
        where TSpec : class, ITrialSpec
        where TEvaluation : class
    {
        foreach (var e in events)
        {
            session.Record(e);
        }
    }

    [Fact]
    public void Completes_trial_after_click_and_settle_then_advances()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.SingleClick), Spec(1, ClickTaskKind.DoubleClick));
        session.BeginTrial(Target, Ms(0));
        Feed(session, AtTarget().Click().Build());

        Assert.False(session.Tick(Ms(100)));
        Assert.True(session.Tick(Ms(680)));

        var result = Assert.Single(session.Results);
        Assert.Equal(ClickTrialOutcome.Success, result.Evaluation!.Outcome);
        Assert.Equal(Target, result.Layout);
        Assert.False(session.HasActiveTrial);
        Assert.Equal(ClickTaskKind.DoubleClick, session.CurrentSpec!.Kind);
    }

    [Fact]
    public void Click_protocol_settle_time_is_at_least_double_click_time()
    {
        Assert.Equal(Thresholds.DoubleClickTime, new ClickTrialProtocol(Thresholds, TimeSpan.FromMilliseconds(100)).SettleTime);
    }

    [Fact]
    public void Events_without_active_trial_are_ignored()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.SingleClick));
        Feed(session, AtTarget().Click().Build());

        session.BeginTrial(Target, Ms(1000));

        Assert.Empty(session.CurrentEvents);
        Assert.False(session.Tick(Ms(5000)));
    }

    [Fact]
    public void Finishes_after_last_trial()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.SingleClick));
        session.BeginTrial(Target, Ms(0));
        Feed(session, AtTarget().Click().Build());
        session.Tick(Ms(1000));

        Assert.Equal(TrialSessionState.Finished, session.State);
        Assert.Null(session.CurrentSpec);
    }

    [Fact]
    public void Empty_plan_finishes_immediately()
    {
        var session = StartedSession();

        Assert.Equal(TrialSessionState.Finished, session.State);
    }

    [Fact]
    public void Skip_records_skipped_trial_without_evaluation()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.SingleClick), Spec(1, ClickTaskKind.SingleClick));
        session.BeginTrial(Target, Ms(0));

        session.Skip(Ms(3000));

        var record = Assert.Single(session.Results);
        Assert.True(record.Skipped);
        Assert.Null(record.Evaluation);
        Assert.Equal(1, session.CurrentIndex);
    }

    [Fact]
    public void Skip_requires_active_trial()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.SingleClick));

        Assert.Throws<InvalidOperationException>(() => session.Skip(Ms(0)));
    }

    [Fact]
    public void Pause_discards_running_trial_and_resume_repeats_it()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.DoubleClick));
        session.BeginTrial(Target, Ms(0));
        Feed(session, AtTarget().Click().Build());

        session.Pause();
        Assert.False(session.HasActiveTrial);
        Assert.Equal(0, session.CurrentIndex);
        Assert.Throws<InvalidOperationException>(() => session.CurrentLayout);

        session.Resume();
        session.BeginTrial(Target, Ms(5000));
        Feed(session, new InputSequenceBuilder(Target.Center, Ms(5000)).DoubleClick(TimeSpan.FromMilliseconds(100)).Build());
        Assert.True(session.Tick(Ms(7000)));
        Assert.Equal(ClickTrialOutcome.Success, Assert.Single(session.Results).Evaluation!.Outcome);
    }

    [Fact]
    public void Abort_keeps_completed_results()
    {
        var session = StartedSession(Spec(0, ClickTaskKind.SingleClick), Spec(1, ClickTaskKind.SingleClick));
        session.BeginTrial(Target, Ms(0));
        Feed(session, AtTarget().Click().Build());
        session.Tick(Ms(1000));
        session.BeginTrial(Target, Ms(1000));

        session.Abort();

        Assert.Equal(TrialSessionState.Aborted, session.State);
        Assert.Single(session.Results);
        Assert.Throws<InvalidOperationException>(() => session.BeginTrial(Target, Ms(2000)));
    }

    [Fact]
    public void Summary_excludes_practice_and_counts_skips_separately()
    {
        var session = StartedSession(
            Spec(0, ClickTaskKind.SingleClick, practice: true),
            Spec(1, ClickTaskKind.SingleClick),
            Spec(2, ClickTaskKind.SingleClick),
            Spec(3, ClickTaskKind.SingleClick));

        // Übung: Fehler, zählt nicht
        session.BeginTrial(Target, Ms(0));
        Feed(session, At(0, 0).Click().Build());
        session.Tick(Ms(1000));

        // Erfolg
        session.BeginTrial(Target, Ms(0));
        Feed(session, AtTarget().Click().Build());
        session.Tick(Ms(1000));

        // Fehler: Drag
        session.BeginTrial(Target, Ms(0));
        Feed(session, AtTarget().ClickWithDrift(10, 0, TimeSpan.FromMilliseconds(80)).Build());
        session.Tick(Ms(1000));

        // Übersprungen
        session.BeginTrial(Target, Ms(0));
        session.Skip(Ms(1000));

        var summary = Assert.Single(ClickBatterySummary.Create(session.Results));
        Assert.Equal(ClickTaskKind.SingleClick, summary.Key);
        Assert.Equal(2, summary.ValidTrials);
        Assert.Equal(1, summary.Successes);
        Assert.Equal(1, summary.SkippedTrials);
        Assert.Equal(0.5, summary.ErrorRate);
        Assert.Equal(1, summary.ErrorCounts[ClickTrialOutcome.DragTriggered]);
    }
}
