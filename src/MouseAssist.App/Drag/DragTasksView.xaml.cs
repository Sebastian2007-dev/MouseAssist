using System.Windows.Controls;
using MouseAssist.App.Trials;

namespace MouseAssist.App.Drag;

/// <summary>Ansicht der Drag-Aufgabe (D05). DataContext: <see cref="DragTasksViewModel"/>.</summary>
public partial class DragTasksView : UserControl
{
    public DragTasksView()
    {
        InitializeComponent();
        TrialRunnerViewSupport.Attach(this, TaskSurface);
    }
}
