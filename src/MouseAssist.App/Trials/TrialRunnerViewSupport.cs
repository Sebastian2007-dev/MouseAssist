using System.Windows;
using System.Windows.Threading;
using MouseAssist.App.Input;

namespace MouseAssist.App.Trials;

/// <summary>Verbindet eine Aufgabenansicht mit ihrem <see cref="ITrialRunner"/>: Mausfläche, Taktgeber und Flächenumrechnung.</summary>
internal static class TrialRunnerViewSupport
{
    public static void Attach(FrameworkElement view, FrameworkElement surface)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) => (view.DataContext as ITrialRunner)?.Tick();
        view.Loaded += (_, _) => timer.Start();
        view.Unloaded += (_, _) => timer.Stop();

        MouseSurface.Attach(surface, () => view.DataContext as ITrialRunner);

        var elementSurface = new ElementSurface(surface);
        view.DataContextChanged += (_, _) =>
        {
            if (view.DataContext is ITrialRunner runner)
            {
                runner.Surface = elementSurface;
            }
        };
    }
}
