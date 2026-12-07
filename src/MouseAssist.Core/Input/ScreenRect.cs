namespace MouseAssist.Core.Input;

/// <summary>
/// Rechteck in physischen Bildschirmpixeln (virtueller Bildschirm). Halboffen: Pixel <see cref="Left"/> bis
/// <see cref="Right"/> − 1 gehören dazu, genau wie bei Windows-RECTs.
/// </summary>
public readonly record struct ScreenRect
{
    public ScreenRect(int left, int top, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        Left = left;
        Top = top;
        Width = width;
        Height = height;
    }

    public int Left { get; }

    public int Top { get; }

    public int Width { get; }

    public int Height { get; }

    public long Right => (long)Left + Width;

    public long Bottom => (long)Top + Height;

    public ScreenPoint Center => new((int)(Left + ((long)Width / 2)), (int)(Top + ((long)Height / 2)));

    public static ScreenRect FromEdges(int left, int top, int right, int bottom) =>
        new(left, top, checked(right - left), checked(bottom - top));

    public bool Contains(ScreenPoint point) =>
        point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;

    public override string ToString() => $"[{Left}, {Top}, {Width}×{Height}]";
}
