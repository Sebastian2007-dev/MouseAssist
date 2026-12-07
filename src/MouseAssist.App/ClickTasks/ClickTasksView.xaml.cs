using System.Windows.Controls;
using MouseAssist.App.Trials;

namespace MouseAssist.App.ClickTasks;

/// <summary>Ansicht der Klickaufgaben (D04). DataContext: <see cref="ClickTasksViewModel"/>.</summary>
public partial class ClickTasksView : UserControl
{
    public ClickTasksView()
    {
        InitializeComponent();
        TrialRunnerViewSupport.Attach(this, TaskSurface);
    }
}
