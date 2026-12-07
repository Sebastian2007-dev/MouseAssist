using MouseAssist.Core.Input;
using MouseAssist.Core.Input.Synthetic;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Explorer;
using static MouseAssist.Tests.Diagnostics.Clicks.ClickTestData;

namespace MouseAssist.Tests.Diagnostics.Explorer;

public class ExplorerSimulatorTests
{
    /// <summary>Zeilen 300×30: Datei „a“ (y 0–29), Datei „b“ (30–59), Ordner „f“ (60–89); darunter leere Fläche.</summary>
    internal static readonly ExplorerLayout Layout = new(
    [
        ("a", new ScreenRect(0, 0, 300, 30)),
        ("b", new ScreenRect(0, 30, 300, 30)),
        ("f", new ScreenRect(0, 60, 300, 30)),
    ]);

    internal static readonly ScreenPoint A = new(100, 15);
    internal static readonly ScreenPoint B = new(100, 45);
    internal static readonly ScreenPoint Folder = new(100, 75);
    internal static readonly ScreenPoint Empty = new(100, 200);

    internal static bool IsFolder(string id) => id == "f";

    private static IReadOnlyList<ExplorerAction> Run(InputSequenceBuilder builder, string? selected = null, int extraMs = 0) =>
        ExplorerSimulator.Run(builder.Build(), Layout, IsFolder, Thresholds, builder.Now + TimeSpan.FromMilliseconds(extraMs), selected);

    private static ExplorerActionKind[] Kinds(IEnumerable<ExplorerAction> actions) => actions.Select(a => a.Kind).ToArray();

    [Fact]
    public void Single_click_selects()
    {
        var actions = Run(new InputSequenceBuilder(A).Click(), extraMs: 2000);

        Assert.Equal([ExplorerActionKind.Select], Kinds(actions));
        Assert.Equal("a", actions[0].ItemId);
    }

    [Fact]
    public void Fast_double_click_opens()
    {
        var actions = Run(new InputSequenceBuilder(A).DoubleClick(TimeSpan.FromMilliseconds(100)), extraMs: 2000);

        Assert.Equal([ExplorerActionKind.Select, ExplorerActionKind.Open], Kinds(actions));
        Assert.Equal("a", actions[1].ItemId);
    }

    [Fact]
    public void Fast_double_click_on_preselected_item_opens_without_rename()
    {
        var actions = Run(new InputSequenceBuilder(A).DoubleClick(TimeSpan.FromMilliseconds(100)), selected: "a", extraMs: 2000);

        Assert.Equal([ExplorerActionKind.Open], Kinds(actions));
    }

    [Fact]
    public void Slow_double_click_starts_rename_instead_of_open()
    {
        // Down1 → Down2 = 80 + 500 ms ≥ Doppelklickzeit: zweiter Klick auf markierte Datei → Umbenennen
        var builder = new InputSequenceBuilder(A).Click().Wait(500).Click();

        var actions = Run(builder, extraMs: 499);
        Assert.Equal([ExplorerActionKind.Select], Kinds(actions)); // Timer noch nicht abgelaufen

        actions = Run(builder, extraMs: 500);
        Assert.Equal([ExplorerActionKind.Select, ExplorerActionKind.RenameStarted], Kinds(actions));
        Assert.Equal(builder.Now + TimeSpan.FromMilliseconds(500), actions[1].Time);
    }

    [Fact]
    public void Single_click_on_preselected_item_starts_rename()
    {
        Assert.Equal([ExplorerActionKind.RenameStarted], Kinds(Run(new InputSequenceBuilder(A).Click(), selected: "a", extraMs: 600)));
    }

    [Fact]
    public void Drag_onto_folder_moves()
    {
        var actions = Run(new InputSequenceBuilder(A).Drag(Folder, TimeSpan.FromMilliseconds(300)));

        Assert.Equal([ExplorerActionKind.Select, ExplorerActionKind.DragStarted, ExplorerActionKind.Moved], Kinds(actions));
        Assert.Equal("a", actions[2].ItemId);
        Assert.Equal("f", actions[2].DestinationId);
    }

    [Fact]
    public void Accidental_drag_while_double_clicking_moves_into_neighbour_folder()
    {
        // Datei „b“ direkt über dem Ordner: beim zweiten Klick rutscht die Hand 35 px nach unten
        var builder = new InputSequenceBuilder(B).Click().Wait(100).Down().MoveTo(Folder, TimeSpan.FromMilliseconds(60), 3).Up();

        var actions = Run(builder);

        Assert.Contains(actions, a => a is { Kind: ExplorerActionKind.Moved, ItemId: "b", DestinationId: "f" });
    }

    [Fact]
    public void Drag_within_threshold_is_a_click()
    {
        var actions = Run(new InputSequenceBuilder(A).ClickWithDrift(4, 0, TimeSpan.FromMilliseconds(80)), extraMs: 2000);

        Assert.Equal([ExplorerActionKind.Select], Kinds(actions));
    }

    [Fact]
    public void Drop_on_empty_space_or_file_cancels_drag()
    {
        Assert.Equal(ExplorerActionKind.DragCancelled, Run(new InputSequenceBuilder(A).Drag(Empty, TimeSpan.FromMilliseconds(300)))[^1].Kind);
        Assert.Equal(ExplorerActionKind.DragCancelled, Run(new InputSequenceBuilder(A).Drag(B, TimeSpan.FromMilliseconds(300)))[^1].Kind);
    }

    [Fact]
    public void Drag_cancels_pending_rename()
    {
        var builder = new InputSequenceBuilder(A).Click().Wait(100).Drag(Empty, TimeSpan.FromMilliseconds(300));

        Assert.DoesNotContain(Run(builder, selected: "a", extraMs: 2000), a => a.Kind == ExplorerActionKind.RenameStarted);
    }

    [Fact]
    public void Click_on_empty_space_deselects()
    {
        Assert.Equal([ExplorerActionKind.Deselect], Kinds(Run(new InputSequenceBuilder(Empty).Click(), selected: "a", extraMs: 2000)));
    }

    [Fact]
    public void Right_click_selects_and_opens_context_menu()
    {
        Assert.Equal(
            [ExplorerActionKind.Select, ExplorerActionKind.ContextMenu],
            Kinds(Run(new InputSequenceBuilder(B).Click(MouseButton.Right), extraMs: 2000)));
    }

    [Fact]
    public void Clicking_another_item_cancels_pending_rename()
    {
        var builder = new InputSequenceBuilder(A).Click().Wait(100).MoveTo(B).Click();

        var actions = Run(builder, selected: "a", extraMs: 2000);

        Assert.DoesNotContain(actions, a => a.Kind == ExplorerActionKind.RenameStarted);
        Assert.Equal("b", actions[^1].ItemId);
    }

    [Fact]
    public void Rename_fires_before_later_event_when_due()
    {
        var events = new InputSequenceBuilder(A).Click().Wait(2000).MoveBy(1, 0).Build();

        var actions = ExplorerSimulator.Run(events, Layout, IsFolder, Thresholds, MonotonicTimestamp.Zero, "a");

        Assert.Equal([ExplorerActionKind.RenameStarted], Kinds(actions));
    }
}
