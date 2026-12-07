using System.Windows.Controls;

namespace MouseAssist.App.Reporting;

/// <summary>Auswertung und Export. DataContext: <see cref="ReportViewModel"/>.</summary>
public partial class ReportView : UserControl
{
    public ReportView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true && DataContext is ReportViewModel vm)
            {
                vm.Refresh();
            }
        };
    }
}
