using System.Windows.Controls;
using MouseAssist.App.Trials;

namespace MouseAssist.App.ExplorerTasks;

/// <summary>Ansicht der Explorer-Simulation (D05). DataContext: <see cref="ExplorerTasksViewModel"/>.</summary>
public partial class ExplorerTasksView : UserControl
{
    public ExplorerTasksView()
    {
        InitializeComponent();
        TrialRunnerViewSupport.Attach(this, TaskSurface);
    }
}
