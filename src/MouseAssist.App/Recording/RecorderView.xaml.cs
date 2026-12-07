using System.Windows.Controls;
using MouseAssist.App.Input;

namespace MouseAssist.App.Recording;

/// <summary>Ansicht des lokalen Ereignisrekorders (D03). DataContext: <see cref="RecorderViewModel"/>.</summary>
public partial class RecorderView : UserControl
{
    public RecorderView()
    {
        InitializeComponent();
        MouseSurface.Attach(TestSurface, () => DataContext as IMouseInputSink);
    }
}
