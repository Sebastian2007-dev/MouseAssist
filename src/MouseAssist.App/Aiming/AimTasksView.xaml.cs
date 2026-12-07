using System.Windows.Controls;
using MouseAssist.App.Trials;

namespace MouseAssist.App.Aiming;

/// <summary>Ansicht des Zielen-Tests. DataContext: <see cref="AimTasksViewModel"/>.</summary>
public partial class AimTasksView : UserControl
{
    public AimTasksView()
    {
        InitializeComponent();
        TrialRunnerViewSupport.Attach(this, TaskSurface);
    }
}
