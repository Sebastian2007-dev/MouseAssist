using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Explorer;

/// <summary>
/// Bildet nach, wie der Windows Explorer (Detailansicht) Mauseingaben deutet. Vereinfachte Nachbildung, im Pilot
/// gegen den echten Explorer zu prüfen:
/// <list type="bullet">
/// <item>Down auf Eintrag markiert ihn; Down auf leere Fläche hebt die Markierung auf.</item>
/// <item>Zwei Downs, die Windows als Doppelklick wertet, öffnen den Eintrag unter dem zweiten Down.</item>
/// <item>Bewegung über die Drag-Schwelle bei gedrückter linker Taste beginnt Ziehen; Ablegen auf einen anderen Ordner verschiebt.</item>
/// <item>Klick (ohne Ziehen) auf einen bereits markierten Eintrag startet nach Ablauf der Doppelklickzeit das Umbenennen,
/// sofern kein Doppelklick folgt (klassisches versehentliches Umbenennen bei zu langsamem Doppelklick).</item>
/// <item>Rechtsklick markiert und öffnet das Kontextmenü.</item>
/// </list>
/// Es werden keine Dateien berührt; das Ergebnis ist nur eine Aktionsliste.
/// </summary>
public static class ExplorerSimulator
{
    /// <param name="now">Zeitpunkt der Auswertung; fällige Umbenenn-Timer bis hierhin werden ausgelöst.</param>
    public static IReadOnlyList<ExplorerAction> Run(
        IReadOnlyList<InputEvent> events,
        ExplorerLayout layout,
        Func<string, bool> isFolder,
        GestureThresholds thresholds,
        MonotonicTimestamp now,
        string? initiallySelectedId = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(isFolder);
        ArgumentNullException.ThrowIfNull(thresholds);

        var state = new State(layout, isFolder, thresholds, initiallySelectedId);
        foreach (var e in events)
        {
            state.FirePendingRename(e.Timestamp);
            state.Handle(e);
        }

        state.FirePendingRename(now);
        return state.Actions;
    }

    private sealed class State(ExplorerLayout layout, Func<string, bool> isFolder, GestureThresholds thresholds, string? selected)
    {
        private readonly List<ExplorerAction> _actions = [];
        private string? _selected = selected;
        private (string ItemId, MonotonicTimestamp Due)? _pendingRename;
        private (MonotonicTimestamp Time, ScreenPoint Position)? _lastLeftDown;
        private Press? _press;

        public IReadOnlyList<ExplorerAction> Actions => _actions;

        public void FirePendingRename(MonotonicTimestamp time)
        {
            if (_pendingRename is { } pending && time >= pending.Due)
            {
                _actions.Add(new(ExplorerActionKind.RenameStarted, pending.Due, pending.ItemId));
                _pendingRename = null;
            }
        }

        public void Handle(InputEvent e)
        {
            switch (e.Kind)
            {
                case InputEventKind.ButtonDown when e.Button == MouseButton.Left:
                    LeftDown(e);
                    break;
                case InputEventKind.Move:
                    Move(e);
                    break;
                case InputEventKind.ButtonUp when e.Button == MouseButton.Left:
                    LeftUp(e);
                    break;
                case InputEventKind.ButtonDown when e.Button == MouseButton.Right:
                    _pendingRename = null;
                    _lastLeftDown = null;
                    if (layout.HitTest(e.Position) is { } rightItem)
                    {
                        SelectItem(rightItem, e.Timestamp);
                    }

                    break;
                case InputEventKind.ButtonUp when e.Button == MouseButton.Right:
                    _actions.Add(new(ExplorerActionKind.ContextMenu, e.Timestamp, layout.HitTest(e.Position)));
                    break;
            }
        }

        private void LeftDown(InputEvent e)
        {
            var item = layout.HitTest(e.Position);
            _pendingRename = null;

            if (_lastLeftDown is { } last && thresholds.FormsDoubleClick(last.Time, last.Position, e.Timestamp, e.Position))
            {
                _lastLeftDown = null;
                if (item is not null)
                {
                    SelectItem(item, e.Timestamp);
                    _actions.Add(new(ExplorerActionKind.Open, e.Timestamp, item));
                }

                _press = new Press(item, e.Position, WasSelected: true, IsSecondOfDoubleClick: true);
                return;
            }

            _lastLeftDown = (e.Timestamp, e.Position);
            var wasSelected = item is not null && item == _selected;
            if (item is null)
            {
                if (_selected is not null)
                {
                    _actions.Add(new(ExplorerActionKind.Deselect, e.Timestamp, _selected));
                    _selected = null;
                }
            }
            else
            {
                SelectItem(item, e.Timestamp);
            }

            _press = new Press(item, e.Position, wasSelected, IsSecondOfDoubleClick: false);
        }

        private void Move(InputEvent e)
        {
            if (_press is { ItemId: { } item, IsDragging: false } press && thresholds.ExceedsDragArea(press.DownPosition, e.Position))
            {
                _press = press with { IsDragging = true };
                _pendingRename = null;
                _lastLeftDown = null;
                _actions.Add(new(ExplorerActionKind.DragStarted, e.Timestamp, item));
            }
        }

        private void LeftUp(InputEvent e)
        {
            if (_press is not { } press)
            {
                return;
            }

            _press = null;
            var itemUnderPointer = layout.HitTest(e.Position);

            if (press.IsDragging)
            {
                if (itemUnderPointer is not null && itemUnderPointer != press.ItemId && isFolder(itemUnderPointer))
                {
                    _actions.Add(new(ExplorerActionKind.Moved, e.Timestamp, press.ItemId, itemUnderPointer));
                }
                else
                {
                    _actions.Add(new(ExplorerActionKind.DragCancelled, e.Timestamp, press.ItemId));
                }

                return;
            }

            if (!press.IsSecondOfDoubleClick && press.WasSelected && press.ItemId is not null && itemUnderPointer == press.ItemId)
            {
                _pendingRename = (press.ItemId, e.Timestamp + thresholds.DoubleClickTime);
            }
        }

        private void SelectItem(string item, MonotonicTimestamp time)
        {
            if (_selected != item)
            {
                _selected = item;
                _actions.Add(new(ExplorerActionKind.Select, time, item));
            }
        }

        private sealed record Press(string? ItemId, ScreenPoint DownPosition, bool WasSelected, bool IsSecondOfDoubleClick)
        {
            public bool IsDragging { get; init; }
        }
    }
}
