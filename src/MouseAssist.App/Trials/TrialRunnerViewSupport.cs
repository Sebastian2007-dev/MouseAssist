using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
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
        if (surface is Canvas canvas)
        {
            canvas.PreviewMouseDown += (_, e) => ShowRipple(canvas, e.GetPosition(canvas));
        }

        var elementSurface = new ElementSurface(surface);
        view.DataContextChanged += (_, _) =>
        {
            if (view.DataContext is ITrialRunner runner)
            {
                runner.Surface = elementSurface;
            }
        };
    }

    /// <summary>Sofortige, neutrale Rückmeldung an der Klickstelle (sagt nichts über richtig/falsch).</summary>
    private static void ShowRipple(Canvas canvas, Point position)
    {
        const double size = 44;
        var scale = new ScaleTransform(0.3, 0.3);
        var ring = new Ellipse
        {
            Width = size,
            Height = size,
            StrokeThickness = 3,
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = scale,
        };
        ring.SetResourceReference(Shape.StrokeProperty, "App.Accent");
        Canvas.SetLeft(ring, position.X - (size / 2));
        Canvas.SetTop(ring, position.Y - (size / 2));
        canvas.Children.Add(ring);

        var duration = TimeSpan.FromMilliseconds(380);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation(0.9, 0, duration);
        fade.Completed += (_, _) => canvas.Children.Remove(ring);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.3, 1.3, duration) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.3, 1.3, duration) { EasingFunction = ease });
        ring.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
