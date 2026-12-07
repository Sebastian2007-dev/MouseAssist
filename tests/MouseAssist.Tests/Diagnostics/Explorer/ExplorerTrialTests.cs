using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Diagnostics.Explorer;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;
using static MouseAssist.Tests.Diagnostics.Explorer.ExplorerSimulatorTests;

namespace MouseAssist.Tests.Diagnostics.Explorer;

public class ExplorerTrialTests
{
    private static readonly ExplorerItem[] Items =
    [
        new("a", "a.txt", false),
        new("b", "b.txt", false),
        new("f", "Ordner", true),
    ];

    private static readonly ExplorerTrialProtocol Protocol = new(Thresholds, TimeSpan.FromMilliseconds(800));

    private static ExplorerTrialSpec Spec(ExplorerTaskKind kind, string target = "a", string? destination = null, string? selected = null) =>
        new(0, false, kind, target, destination, selected, Items);

    private static ExplorerTrialEvaluation Evaluate(ExplorerTrialSpec spec, InputSequenceBuilder builder, int extraMs = 2000) =>
        Protocol.Evaluate(spec, Layout, builder.Build(), builder.Now + TimeSpan.FromMilliseconds(extraMs));

    [Fact]
    public void Open_task_success()
    {
        var evaluation = Evaluate(Spec(ExplorerTaskKind.Open), new InputSequenceBuilder(A).DoubleClick(TimeSpan.FromMilliseconds(100)));

        Assert.Equal(ExplorerTrialOutcome.Success, evaluation.Outcome);
        Assert.True(evaluation.ExpectedActionPerformed);
        Assert.Equal(0, evaluation.UnintendedActionCount);
    }

    [Fact]
    public void Open_task_with_slow_double_click_on_preselected_file_is_unintended_rename()
    {
        var evaluation = Evaluate(Spec(ExplorerTaskKind.Open, selected: "a"), new InputSequenceBuilder(A).Click().Wait(500).Click());

        Assert.Equal(ExplorerTrialOutcome.UnintendedRename, evaluation.Outcome);
    }

    [Fact]
    public void Open_task_with_drag_into_folder_is_unintended_move()
    {
        var evaluation = Evaluate(Spec(ExplorerTaskKind.Open, target: "b"), new InputSequenceBuilder(B).Click().Wait(100).Drag(Folder, TimeSpan.FromMilliseconds(80), 3));

        Assert.Equal(ExplorerTrialOutcome.UnintendedMove, evaluation.Outcome);
    }

    [Fact]
    public void Opening_other_file_is_wrong_item()
    {
        Assert.Equal(ExplorerTrialOutcome.WrongItem, Evaluate(Spec(ExplorerTaskKind.Open), new InputSequenceBuilder(B).DoubleClick(TimeSpan.FromMilliseconds(100))).Outcome);
    }

    [Fact]
    public void Move_task_success_and_unintended_open_first_wins()
    {
        Assert.Equal(ExplorerTrialOutcome.Success, Evaluate(Spec(ExplorerTaskKind.Move, destination: "f"), new InputSequenceBuilder(A).Drag(Folder, TimeSpan.FromMilliseconds(300))).Outcome);

        var openedFirst = new InputSequenceBuilder(A).DoubleClick(TimeSpan.FromMilliseconds(100)).Wait(1000).Drag(Folder, TimeSpan.FromMilliseconds(300));
        var evaluation = Evaluate(Spec(ExplorerTaskKind.Move, destination: "f"), openedFirst);
        Assert.Equal(ExplorerTrialOutcome.UnintendedOpen, evaluation.Outcome);
        Assert.True(evaluation.ExpectedActionPerformed);
    }

    [Fact]
    public void Rename_task_success()
    {
        Assert.Equal(ExplorerTrialOutcome.Success, Evaluate(Spec(ExplorerTaskKind.Rename), new InputSequenceBuilder(A).Click().Wait(800).Click()).Outcome);
    }

    [Fact]
    public void Only_selecting_is_no_action()
    {
        Assert.Equal(ExplorerTrialOutcome.NoAction, Evaluate(Spec(ExplorerTaskKind.Open), new InputSequenceBuilder(A).Click()).Outcome);
    }

    [Fact]
    public void Trial_completes_only_after_state_change_and_settle()
    {
        var spec = Spec(ExplorerTaskKind.Open);
        var selectOnly = new InputSequenceBuilder(A).Click();
        Assert.False(Protocol.IsComplete(spec, Layout, selectOnly.Build(), selectOnly.Now + TimeSpan.FromSeconds(30)));

        var open = new InputSequenceBuilder(A).DoubleClick(TimeSpan.FromMilliseconds(100));
        Assert.False(Protocol.IsComplete(spec, Layout, open.Build(), open.Now + TimeSpan.FromMilliseconds(799)));
        Assert.True(Protocol.IsComplete(spec, Layout, open.Build(), open.Now + TimeSpan.FromMilliseconds(800)));
    }

    [Fact]
    public void Planner_creates_balanced_reproducible_plan_with_dummy_items()
    {
        var plan = ExplorerBatteryPlanner.Create(new ExplorerBatteryOptions(), seed: 11);

        Assert.Equal(18, plan.Count);
        Assert.All(plan.Take(3), s => Assert.True(s.IsPractice));
        Assert.All(Enum.GetValues<ExplorerTaskKind>(), k => Assert.Equal(5, plan.Count(s => !s.IsPractice && s.Kind == k)));
        Assert.All(plan, s =>
        {
            Assert.False(s.Target.IsFolder);
            Assert.Equal(s.Kind == ExplorerTaskKind.Move, s.Destination is { IsFolder: true });
            Assert.True(s.InitiallySelectedId is null || (s.Kind == ExplorerTaskKind.Open && s.InitiallySelectedId == s.TargetId));
        });

        var again = ExplorerBatteryPlanner.Create(new ExplorerBatteryOptions(), seed: 11);
        Assert.Equal(plan.Select(s => (s.Kind, s.TargetId, s.DestinationId, string.Join(",", s.Items.Select(i => i.Id)))),
                     again.Select(s => (s.Kind, s.TargetId, s.DestinationId, string.Join(",", s.Items.Select(i => i.Id)))));
    }
}
