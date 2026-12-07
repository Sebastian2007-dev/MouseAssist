using System.Collections.ObjectModel;
using MouseAssist.App.Trials;
using MouseAssist.Core.Input;
using MouseAssist.Core.Time;
using MouseAssist.Diagnostics.Explorer;
using MouseAssist.Diagnostics.Reporting;
using MouseAssist.Diagnostics.Trials;

namespace MouseAssist.App.ExplorerTasks;

/// <summary>
/// Explorer-Simulation (D05): Öffnen, Verschieben und Umbenennen in einer nachgebildeten Detailansicht.
/// Die Darstellung wird nach jedem Ereignis aus <see cref="ExplorerSimulator"/> abgeleitet, damit die Testperson
/// dieselben Folgen sieht, die der echte Explorer hätte. Es werden keine echten Dateien verwendet.
/// </summary>
internal sealed class ExplorerTasksViewModel(TimeProvider timeProvider, Func<GestureThresholds> thresholds)
    : TrialRunnerViewModel<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation>(timeProvider, thresholds, "Explorer-Aufgaben _starten")
{
    private const double RowHeight = 40;
    private const double RowWidth = 460;
    private const double TitleHeight = 44;
    private const double EmptySpaceBelow = 90;

    private ExplorerTrialProtocol? _protocol;
    private bool _isVisible;
    private double _windowLeft;
    private double _windowTop;
    private double _windowWidth;
    private double _windowHeight;
    private bool _isGhostVisible;
    private double _ghostLeft;
    private double _ghostTop;
    private string _ghostText = string.Empty;

    public ObservableCollection<ExplorerRowViewModel> Rows { get; } = [];

    public bool IsVisible { get => _isVisible; private set => SetProperty(ref _isVisible, value); }

    public double WindowLeft { get => _windowLeft; private set => SetProperty(ref _windowLeft, value); }

    public double WindowTop { get => _windowTop; private set => SetProperty(ref _windowTop, value); }

    public double WindowWidth { get => _windowWidth; private set => SetProperty(ref _windowWidth, value); }

    public double WindowHeight { get => _windowHeight; private set => SetProperty(ref _windowHeight, value); }

    public bool IsGhostVisible { get => _isGhostVisible; private set => SetProperty(ref _isGhostVisible, value); }

    public double GhostLeft { get => _ghostLeft; private set => SetProperty(ref _ghostLeft, value); }

    public double GhostTop { get => _ghostTop; private set => SetProperty(ref _ghostTop, value); }

    public string GhostText { get => _ghostText; private set => SetProperty(ref _ghostText, value); }

    protected override string TaskGroup => "explorer";

    protected override IReadOnlyList<TrialResultRow> ToRows(IReadOnlyList<TrialRecord<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation>> results) =>
        TrialRows.FromExplorer(results);

    protected override TrialSession<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation> CreateSession(int seed)
    {
        _protocol = new ExplorerTrialProtocol(Thresholds, SettleTime);
        return new(ExplorerBatteryPlanner.Create(new ExplorerBatteryOptions(), seed), _protocol);
    }

    protected override ExplorerLayout PresentTrial(ExplorerTrialSpec spec, ITargetSurface surface)
    {
        WindowWidth = RowWidth;
        WindowLeft = Math.Max(SurfaceMargin, (surface.SurfaceWidth - RowWidth) / 2);
        WindowTop = SurfaceMargin;
        WindowHeight = TitleHeight + (spec.Items.Count * RowHeight) + EmptySpaceBelow;

        Rows.Clear();
        var bounds = new List<(string, ScreenRect)>();
        for (var i = 0; i < spec.Items.Count; i++)
        {
            var top = WindowTop + TitleHeight + (i * RowHeight);
            var item = spec.Items[i];
            var isDestination = item.Id == spec.DestinationId;
            var role = isDestination ? "Hierhin" : item.Id == spec.TargetId ? (item.IsFolder ? "Dieser Ordner" : "Diese Datei") : string.Empty;
            var row = new ExplorerRowViewModel(item, WindowLeft, top, RowWidth, RowHeight, role) { IsDestination = isDestination };
            Rows.Add(row);
            bounds.Add((row.Id, surface.ToScreen(row.Left, row.Top, row.Width, row.Height)));
        }

        Feedback = string.Empty;
        IsGhostVisible = false;
        IsVisible = true;
        ApplyState(spec, []);
        return new ExplorerLayout(bounds);
    }

    protected override void UpdateLiveView(ExplorerTrialSpec spec, ExplorerLayout layout, IReadOnlyList<InputEvent> events, MonotonicTimestamp now)
    {
        if (_protocol is null || Surface is null)
        {
            return;
        }

        var actions = _protocol.Simulate(spec, layout, events, now);
        ApplyState(spec, actions);

        // Gezogener Eintrag folgt dem Zeiger; ein Ordner darunter wird als Ablageziel hervorgehoben.
        var drag = actions.LastOrDefault(a => a.Kind is ExplorerActionKind.DragStarted or ExplorerActionKind.Moved or ExplorerActionKind.DragCancelled);
        var dragging = drag is { Kind: ExplorerActionKind.DragStarted } && events.Count > 0;
        IsGhostVisible = dragging;
        if (dragging)
        {
            var pointer = events[^1].Position;
            var p = Surface.FromScreen(pointer);
            GhostLeft = p.X + 14;
            GhostTop = p.Y + 10;
            GhostText = spec.Items.First(i => i.Id == drag!.ItemId).Name;
            var under = layout.HitTest(pointer);
            foreach (var row in Rows)
            {
                row.IsDropTarget = row.IsFolder && row.Id == under && row.Id != drag!.ItemId;
            }
        }
    }

    protected override void HideTrial()
    {
        IsVisible = false;
        IsGhostVisible = false;
        Rows.Clear();
        Feedback = string.Empty;
    }

    protected override string InstructionFor(ExplorerTrialSpec spec) => spec.Kind switch
    {
        ExplorerTaskKind.Open => $"Öffnen Sie die Datei „{spec.Target.Name}“.",
        ExplorerTaskKind.Move => $"Verschieben Sie die Datei „{spec.Target.Name}“ in den Ordner „{spec.Destination!.Name}“.",
        ExplorerTaskKind.Rename =>
            $"Beginnen Sie, die Datei „{spec.Target.Name}“ umzubenennen: einmal anklicken, kurz warten, dann noch einmal auf den Namen klicken.",
        _ => string.Empty,
    };

    protected override string TaskNameFor(ExplorerTrialSpec spec) => KindName(spec.Kind);

    protected override IEnumerable<string> SummarizeResults(IReadOnlyList<TrialRecord<ExplorerTrialSpec, ExplorerLayout, ExplorerTrialEvaluation>> results) =>
        ExplorerBatterySummary.Create(results).Select(s => FormatSummary(s, KindName, Outcome));

    private void ApplyState(ExplorerTrialSpec spec, IReadOnlyList<ExplorerAction> actions)
    {
        var selected = spec.InitiallySelectedId;
        string? renaming = null;
        var gone = new HashSet<string>();

        foreach (var action in actions)
        {
            switch (action.Kind)
            {
                case ExplorerActionKind.Select:
                    selected = action.ItemId;
                    break;
                case ExplorerActionKind.Deselect:
                    selected = null;
                    break;
                case ExplorerActionKind.RenameStarted:
                    renaming = action.ItemId;
                    break;
                case ExplorerActionKind.Moved when action.ItemId is not null:
                    gone.Add(action.ItemId);
                    break;
            }
        }

        foreach (var row in Rows)
        {
            row.IsSelected = row.Id == selected;
            row.IsRenaming = row.Id == renaming;
            row.IsGone = gone.Contains(row.Id);
            row.IsDropTarget = false;
        }

        var name = (string? id) => spec.Items.FirstOrDefault(i => i.Id == id)?.Name ?? "?";
        Feedback = actions.LastOrDefault(a => a.ChangesState) switch
        {
            { Kind: ExplorerActionKind.Open } a => $"„{name(a.ItemId)}“ wurde geöffnet.",
            { Kind: ExplorerActionKind.RenameStarted } a => $"„{name(a.ItemId)}“ wird umbenannt.",
            { Kind: ExplorerActionKind.Moved } a => $"„{name(a.ItemId)}“ wurde in „{name(a.DestinationId)}“ verschoben.",
            _ => string.Empty,
        };
    }

    private static string KindName(ExplorerTaskKind kind) => kind switch
    {
        ExplorerTaskKind.Open => "Datei öffnen",
        ExplorerTaskKind.Move => "Datei verschieben",
        ExplorerTaskKind.Rename => "Umbenennen beginnen",
        _ => kind.ToString(),
    };

    internal static string Outcome(ExplorerTrialOutcome outcome) => outcome switch
    {
        ExplorerTrialOutcome.Success => "erfolgreich",
        ExplorerTrialOutcome.NoAction => "keine Aktion",
        ExplorerTrialOutcome.WrongItem => "falsche Datei bzw. falscher Ordner",
        ExplorerTrialOutcome.UnintendedOpen => "ungewollt geöffnet",
        ExplorerTrialOutcome.UnintendedRename => "ungewollt umbenannt",
        ExplorerTrialOutcome.UnintendedMove => "ungewollt verschoben",
        _ => outcome.ToString(),
    };
}
