namespace Electrostatics.Core.Physics;

// Finite nonzero values use a signed significand with absolute value in [1, 2).
internal readonly record struct ScaledNumber
{
    private ScaledNumber(double significand, int exponent) => (Significand, Exponent) = (significand, exponent);

    private double Significand { get; }
    internal int Exponent { get; }
    internal bool IsZero => Significand == 0;

    internal static ScaledNumber FromDouble(double value) => Normalize(value, 0);

    internal double AtExponent(int exponent) => Math.ScaleB(Significand, Exponent - exponent);

    internal Reading<double> ToReading()
    {
        if (IsZero)
            return Reading<double>.Zero;
        var value = AtExponent(0);
        return double.IsFinite(value) && value != 0 ? Reading<double>.Valid(value) : Reading<double>.OutOfRange;
    }

    internal static ScaledNumber Hypot(ScaledNumber x, ScaledNumber y)
    {
        if (x.IsZero)
            return new(Math.Abs(y.Significand), y.Exponent);
        if (y.IsZero)
            return new(Math.Abs(x.Significand), x.Exponent);

        var exponent = Math.Max(x.Exponent, y.Exponent);
        return Normalize(double.Hypot(x.AtExponent(exponent), y.AtExponent(exponent)), exponent);
    }

    internal static int CompareMagnitude(ScaledNumber a, ScaledNumber b)
    {
        if (a.IsZero || b.IsZero)
            return (b.IsZero ? 1 : 0) - (a.IsZero ? 1 : 0);

        var order = a.Exponent.CompareTo(b.Exponent);
        return order != 0 ? order : Math.Abs(a.Significand).CompareTo(Math.Abs(b.Significand));
    }

    private static ScaledNumber Normalize(double significand, int exponent)
    {
        if (significand == 0)
            return default;
        var shift = Math.ILogB(significand);
        return new(Math.ScaleB(significand, -shift), exponent + shift);
    }

    public static ScaledNumber operator +(ScaledNumber a, ScaledNumber b)
    {
        if (a.IsZero)
            return b;
        if (b.IsZero)
            return a;
        var exponent = Math.Max(a.Exponent, b.Exponent);
        return Normalize(a.AtExponent(exponent) + b.AtExponent(exponent), exponent);
    }

    public static ScaledNumber operator -(ScaledNumber a, ScaledNumber b) =>
        a + new ScaledNumber(-b.Significand, b.Exponent);

    public static ScaledNumber operator *(ScaledNumber a, ScaledNumber b) =>
        Normalize(a.Significand * b.Significand, a.Exponent + b.Exponent);

    public static ScaledNumber operator /(ScaledNumber a, ScaledNumber b) =>
        Normalize(a.Significand / b.Significand, a.Exponent - b.Exponent);
}

internal struct ScaledSum
{
    private ScaledNumber sum;
    private ScaledNumber correction;

    internal readonly ScaledNumber Total => sum + correction;

    internal void Add(ScaledNumber value)
    {
        var next = sum + value;
        correction += ScaledNumber.CompareMagnitude(sum, value) >= 0
            ? (sum - next) + value
            : (value - next) + sum;
        sum = next;
    }
}
