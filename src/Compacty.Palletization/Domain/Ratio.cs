namespace Compacty.Palletization.Domain;

/// <summary>
/// Exact non-negative rational number. Normalized (gcd = 1, positive denominator).
/// </summary>
public readonly struct Ratio : IEquatable<Ratio>, IComparable<Ratio>
{
    public long Numerator { get; }
    public long Denominator { get; }

    public static Ratio Zero => new(0, 1);
    public static Ratio One => new(1, 1);

    private Ratio(long numerator, long denominator)
    {
        Numerator = numerator;
        Denominator = denominator;
    }

    public static Ratio Create(long numerator, long denominator)
    {
        if (denominator <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(denominator), "Denominator must be positive.");
        }

        if (numerator < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(numerator), "Ratio must be non-negative.");
        }

        if (numerator == 0)
        {
            return Zero;
        }

        return FromBig(numerator, denominator);
    }

    public static Ratio FromWhole(long value)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Ratio must be non-negative.");
        }

        return new Ratio(value, 1);
    }

    private static Ratio FromBig(Int128 numerator, Int128 denominator)
    {
        if (denominator <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(denominator), "Denominator must be positive.");
        }

        if (numerator < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(numerator), "Ratio must be non-negative.");
        }

        if (numerator == 0)
        {
            return Zero;
        }

        var gcd = GreatestCommonDivisor(numerator, denominator);
        numerator /= gcd;
        denominator /= gcd;

        if (numerator > long.MaxValue || denominator > long.MaxValue)
        {
            throw new OverflowException("Ratio does not fit into 64-bit components.");
        }

        return new Ratio((long)numerator, (long)denominator);
    }

    private static Int128 GreatestCommonDivisor(Int128 a, Int128 b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }

    public static Ratio Add(Ratio left, Ratio right) =>
        FromBig(
            (Int128)left.Numerator * right.Denominator + (Int128)right.Numerator * left.Denominator,
            (Int128)left.Denominator * right.Denominator);

    public static Ratio Subtract(Ratio left, Ratio right)
    {
        if (left < right)
        {
            throw new InvalidOperationException("Ratio cannot become negative.");
        }

        return FromBig(
            (Int128)left.Numerator * right.Denominator - (Int128)right.Numerator * left.Denominator,
            (Int128)left.Denominator * right.Denominator);
    }

    public static Ratio Divide(Ratio value, long divisor)
    {
        if (divisor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(divisor), "Divisor must be positive.");
        }

        return FromBig(value.Numerator, (Int128)value.Denominator * divisor);
    }

    public static Ratio Multiply(Ratio value, long factor)
    {
        if (factor < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor), "Factor must be non-negative.");
        }

        return FromBig((Int128)value.Numerator * factor, value.Denominator);
    }

    public static Ratio Min(Ratio left, Ratio right) => left <= right ? left : right;

    public static Ratio Max(Ratio left, Ratio right) => left >= right ? left : right;

    public static Ratio operator +(Ratio left, Ratio right) => Add(left, right);

    public static Ratio operator -(Ratio left, Ratio right) => Subtract(left, right);

    public static Ratio operator *(Ratio value, long factor) => Multiply(value, factor);

    public static Ratio operator /(Ratio value, long divisor) => Divide(value, divisor);

    public static bool operator <(Ratio left, Ratio right) => left.CompareTo(right) < 0;

    public static bool operator <=(Ratio left, Ratio right) => left.CompareTo(right) <= 0;

    public static bool operator >(Ratio left, Ratio right) => left.CompareTo(right) > 0;

    public static bool operator >=(Ratio left, Ratio right) => left.CompareTo(right) >= 0;

    public static bool operator ==(Ratio left, Ratio right) => left.Equals(right);

    public static bool operator !=(Ratio left, Ratio right) => !left.Equals(right);

    public int CompareTo(Ratio other)
    {
        var left = (Int128)Numerator * other.Denominator;
        var right = (Int128)other.Numerator * Denominator;
        return left.CompareTo(right);
    }

    public bool Equals(Ratio other) => Numerator == other.Numerator && Denominator == other.Denominator;

    public override bool Equals(object? obj) => obj is Ratio other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Numerator, Denominator);

    public double ToDouble() => (double)Numerator / Denominator;

    public override string ToString() => $"{Numerator}/{Denominator}";
}
