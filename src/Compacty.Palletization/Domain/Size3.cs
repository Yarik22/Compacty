namespace Compacty.Palletization.Domain;

/// <summary>Dimensions in whole millimetres: Width = X, Depth = Y, Height = Z.</summary>
public readonly record struct Size3
{
    public int Width { get; }
    public int Depth { get; }
    public int Height { get; }

    public Size3(int width, int depth, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        }

        if (depth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(depth), "Depth must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        }

        Width = width;
        Depth = depth;
        Height = height;
    }

    public long Volume => (long)Width * Depth * Height;

    public long BaseArea => (long)Width * Depth;

    public override string ToString() => $"{Width}x{Depth}x{Height}";
}

/// <summary>Position in whole millimetres. Origin is the near-bottom-left corner of the pallet.</summary>
public readonly record struct Vec3(int X, int Y, int Z)
{
    public static Vec3 Zero => new(0, 0, 0);
}

public enum Orientation
{
    /// <summary>X = Width, Y = Depth, Z = Height (upright).</summary>
    WDH = 0,

    /// <summary>X = Depth, Y = Width, Z = Height (upright, turned 90 degrees).</summary>
    DWH = 1,

    /// <summary>X = Width, Y = Height, Z = Depth.</summary>
    WHD = 2,

    /// <summary>X = Height, Y = Width, Z = Depth.</summary>
    HWD = 3,

    /// <summary>X = Depth, Y = Height, Z = Width.</summary>
    DHW = 4,

    /// <summary>X = Height, Y = Depth, Z = Width.</summary>
    HDW = 5,
}
