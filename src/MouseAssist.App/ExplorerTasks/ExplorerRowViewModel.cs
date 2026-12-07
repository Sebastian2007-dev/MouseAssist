using MouseAssist.App.Infrastructure;
using MouseAssist.Diagnostics.Explorer;

namespace MouseAssist.App.ExplorerTasks;

/// <summary>Eine Zeile der simulierten Explorer-Liste (Dummy-Eintrag, keine echte Datei).</summary>
/// <param name="role">Hervorhebung: Getestet wird die Bedienung, nicht das Suchen – Ziel und Zielordner sind markiert.</param>
internal sealed class ExplorerRowViewModel(ExplorerItem item, double left, double top, double width, double height, string role = "") : ObservableObject
{
    private bool _isSelected;
    private bool _isRenaming;
    private bool _isDropTarget;
    private bool _isGone;

    public string Id => item.Id;

    public string Name => item.Name;

    public bool IsFolder => item.IsFolder;

    /// <summary>Text der Markierung, z. B. „Diese Datei“ oder „Hierhin“; leer ohne Markierung.</summary>
    public string Role => role;

    public bool IsTarget => role.Length > 0 && !IsDestination;

    public bool IsDestination { get; init; }

    public double Left => left;

    public double Top => top;

    public double Width => width;

    public double Height => height;

    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }

    public bool IsRenaming { get => _isRenaming; set => SetProperty(ref _isRenaming, value); }

    public bool IsDropTarget { get => _isDropTarget; set => SetProperty(ref _isDropTarget, value); }

    /// <summary>In einen Ordner verschoben und daher nicht mehr in der Liste sichtbar.</summary>
    public bool IsGone { get => _isGone; set => SetProperty(ref _isGone, value); }
}
