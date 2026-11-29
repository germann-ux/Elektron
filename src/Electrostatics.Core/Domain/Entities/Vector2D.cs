namespace Electrostatics.Core.Domain.Entities;

public readonly record struct Vector2D(double X, double Y)
{
    public static Vector2D Zero => default;
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y);
    public double Length => double.Hypot(X, Y);
    public double Dot(Vector2D other) => X * other.X + Y * other.Y;

    public static Vector2D operator +(Vector2D a, Vector2D b) => new(a.X + b.X, a.Y + b.Y);
    public static Vector2D operator -(Vector2D a, Vector2D b) => new(a.X - b.X, a.Y - b.Y);
    public static Vector2D operator -(Vector2D v) => new(-v.X, -v.Y);
    public static Vector2D operator *(Vector2D v, double scale) => new(v.X * scale, v.Y * scale);
    public static Vector2D operator /(Vector2D v, double scale) => new(v.X / scale, v.Y / scale);
}
