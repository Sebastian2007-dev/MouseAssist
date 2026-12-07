using MouseAssist.Core.Input;
using MouseAssist.Core.Time;

namespace MouseAssist.Diagnostics.Explorer;

/// <summary>Dummy-Eintrag der Explorer-Simulation. Es existiert keine echte Datei (TESTKONZEPT.md, Abschnitt 1).</summary>
public sealed record ExplorerItem(string Id, string Name, bool IsFolder);

/// <summary>Bildschirmrechtecke der sichtbaren Einträge (Zeile inkl. Symbol und Name).</summary>
public sealed class ExplorerLayout
{
    private readonly IReadOnlyList<(string ItemId, ScreenRect Bounds)> _rows;

    public ExplorerLayout(IEnumerable<(string ItemId, ScreenRect Bounds)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows = rows.ToArray();
    }

    public IReadOnlyList<(string ItemId, ScreenRect Bounds)> Rows => _rows;

    /// <summary>Eintrag unter dem Punkt oder null (leere Fläche).</summary>
    public string? HitTest(ScreenPoint point)
    {
        foreach (var (id, bounds) in _rows)
        {
            if (bounds.Contains(point))
            {
                return id;
            }
        }

        return null;
    }
}

public enum ExplorerActionKind
{
    Select,
    Deselect,

    /// <summary>Datei/Ordner geöffnet (Doppelklick).</summary>
    Open,

    /// <summary>Umbenennen begonnen (langsamer zweiter Klick auf markierten Eintrag).</summary>
    RenameStarted,

    DragStarted,

    /// <summary>Eintrag in einen Ordner verschoben.</summary>
    Moved,

    /// <summary>Gezogen und ohne Wirkung abgelegt (z. B. auf leere Fläche oder sich selbst).</summary>
    DragCancelled,

    ContextMenu,
}

public sealed record ExplorerAction(ExplorerActionKind Kind, MonotonicTimestamp Time, string? ItemId, string? DestinationId = null)
{
    /// <summary>Aktionen, die im echten Explorer etwas verändern oder öffnen.</summary>
    public bool ChangesState => Kind is ExplorerActionKind.Open or ExplorerActionKind.RenameStarted or ExplorerActionKind.Moved;
}
