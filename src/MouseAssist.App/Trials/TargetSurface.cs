using System.Windows;
using MouseAssist.Core.Input;

namespace MouseAssist.App.Trials;

/// <summary>Fläche, auf der Aufgaben platziert werden (Layout-Einheiten = WPF-DIPs).</summary>
internal interface ITargetSurface
{
    double SurfaceWidth { get; }

    double SurfaceHeight { get; }

    /// <summary>Rechnet ein Rechteck in Flächenkoordinaten in physische Bildschirmpixel um.</summary>
    ScreenRect ToScreen(double left, double top, double width, double height);

    /// <summary>Rechnet einen Bildschirmpunkt in Flächenkoordinaten um (z. B. für mitgezogene Objekte).</summary>
    Point FromScreen(ScreenPoint point);
}

internal sealed class ElementSurface(FrameworkElement element) : ITargetSurface
{
    public double SurfaceWidth
    {
        get
        {
            element.UpdateLayout();
            return element.ActualWidth;
        }
    }

    public double SurfaceHeight => element.ActualHeight;

    public ScreenRect ToScreen(double left, double top, double width, double height)
    {
        // Ausstehendes Layout erst anwenden: ändert sich z. B. die Zeilenzahl der Anweisung darüber, verschiebt sich
        // die Fläche. Ohne diesen Schritt läge der gespeicherte Trefferbereich neben dem sichtbaren Ziel.
        element.UpdateLayout();
        var topLeft = element.PointToScreen(new Point(left, top));
        var bottomRight = element.PointToScreen(new Point(left + width, top + height));
        return ScreenRect.FromEdges(
            (int)Math.Round(topLeft.X),
            (int)Math.Round(topLeft.Y),
            (int)Math.Round(bottomRight.X),
            (int)Math.Round(bottomRight.Y));
    }

    public Point FromScreen(ScreenPoint point) => element.PointFromScreen(new Point(point.X, point.Y));
}
