using System.Diagnostics;

namespace AirLearning.Core.Primitives;

/// <summary>Monotonic timestamp in microseconds (T023). Never wall-clock time.</summary>
public readonly record struct MonotonicTimestamp(long Microseconds) : IComparable<MonotonicTimestamp>
{
    private static readonly double TicksToMicros = 1_000_000.0 / Stopwatch.Frequency;

    public static MonotonicTimestamp Now => new((long)(Stopwatch.GetTimestamp() * TicksToMicros));
    public static MonotonicTimestamp FromMilliseconds(double ms) => new((long)(ms * 1000));

    public double Milliseconds => Microseconds / 1000.0;
    public TimeSpan ToTimeSpan() => TimeSpan.FromTicks(Microseconds * 10);

    public static MonotonicTimestamp operator +(MonotonicTimestamp t, TimeSpan d) => new(t.Microseconds + d.Ticks / 10);
    public static TimeSpan operator -(MonotonicTimestamp a, MonotonicTimestamp b) => TimeSpan.FromTicks((a.Microseconds - b.Microseconds) * 10);
    public static bool operator <(MonotonicTimestamp a, MonotonicTimestamp b) => a.Microseconds < b.Microseconds;
    public static bool operator >(MonotonicTimestamp a, MonotonicTimestamp b) => a.Microseconds > b.Microseconds;
    public static bool operator <=(MonotonicTimestamp a, MonotonicTimestamp b) => a.Microseconds <= b.Microseconds;
    public static bool operator >=(MonotonicTimestamp a, MonotonicTimestamp b) => a.Microseconds >= b.Microseconds;
    public int CompareTo(MonotonicTimestamp other) => Microseconds.CompareTo(other.Microseconds);
}

public readonly record struct Point2(double X, double Y)
{
    public static Point2 operator +(Point2 a, Point2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2 operator -(Point2 a, Point2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Point2 operator *(Point2 a, double s) => new(a.X * s, a.Y * s);
    public double Length => Math.Sqrt(X * X + Y * Y);
    public double DistanceTo(Point2 o) => (this - o).Length;
}

public readonly record struct Point3(double X, double Y, double Z)
{
    public Point2 XY => new(X, Y);
}

public readonly record struct IntRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

public readonly record struct RectF(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public static readonly RectF Unit = new(0, 0, 1, 1);
    public bool Contains(Point2 p) => p.X >= X && p.X <= Right && p.Y >= Y && p.Y <= Bottom;
    public bool IsEmpty => Width <= 0 || Height <= 0;
}
