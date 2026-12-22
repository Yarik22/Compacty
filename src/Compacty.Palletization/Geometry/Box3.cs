using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Geometry;

/// <summary>Axis-aligned box in whole millimetres with inclusive bounds (Min &lt;= Max).</summary>
public readonly record struct Box3
{
    public Vec3 Min { get; }
    public Vec3 Max { get; }

    public int MinX => Min.X;
    public int MinY => Min.Y;
    public int MinZ => Min.Z;
    public int MaxX => Max.X;
    public int MaxY => Max.Y;
    public int MaxZ => Max.Z;

    public int Width => Max.X - Min.X;
    public int Depth => Max.Y - Min.Y;
    public int Height => Max.Z - Min.Z;

    public long Volume => (long)Width * Depth * Height;

    public Box3(Vec3 min, Vec3 max)
    {
        if (max.X < min.X || max.Y < min.Y || max.Z < min.Z)
        {
            throw new ArgumentException("Box maximum must not be less than its minimum on any axis.", nameof(max));
        }

        Min = min;
        Max = max;
    }

    public Box3(int minX, int minY, int minZ, int maxX, int maxY, int maxZ)
        : this(new Vec3(minX, minY, minZ), new Vec3(maxX, maxY, maxZ))
    {
    }

    public static Box3 FromOriginSize(Vec3 origin, Size3 size) =>
        new(
            origin,
            new Vec3(
                checked(origin.X + size.Width),
                checked(origin.Y + size.Depth),
                checked(origin.Z + size.Height)));

    public override string ToString() =>
        $"[{Min.X}..{Max.X}) x [{Min.Y}..{Max.Y}) x [{Min.Z}..{Max.Z})";
}

public enum PalletSide
{
    NegativeX = 0,
    PositiveX = 1,
    NegativeY = 2,
    PositiveY = 3,
}

public readonly record struct OverhangMeasure(int NegativeX, int PositiveX, int NegativeY, int PositiveY)
{
    public int Max =>
        Math.Max(Math.Max(NegativeX, PositiveX), Math.Max(NegativeY, PositiveY));

    public bool Exceeds(int toleranceMm) => Max > toleranceMm;
}

public static class BoxGeometry
{
    /// <summary>True when the boxes overlap with positive volume on every axis. Touching faces do not overlap.</summary>
    public static bool Overlaps(Box3 a, Box3 b) =>
        a.Min.X < b.Max.X && b.Min.X < a.Max.X &&
        a.Min.Y < b.Max.Y && b.Min.Y < a.Max.Y &&
        a.Min.Z < b.Max.Z && b.Min.Z < a.Max.Z;

    public static bool Contains(Box3 outer, Box3 inner) =>
        outer.Min.X <= inner.Min.X && inner.Max.X <= outer.Max.X &&
        outer.Min.Y <= inner.Min.Y && inner.Max.Y <= outer.Max.Y &&
        outer.Min.Z <= inner.Min.Z && inner.Max.Z <= outer.Max.Z;

    public static long IntersectionVolume(Box3 a, Box3 b)
    {
        var dx = Math.Max(0, Math.Min(a.Max.X, b.Max.X) - Math.Max(a.Min.X, b.Min.X));
        var dy = Math.Max(0, Math.Min(a.Max.Y, b.Max.Y) - Math.Max(a.Min.Y, b.Min.Y));
        var dz = Math.Max(0, Math.Min(a.Max.Z, b.Max.Z) - Math.Max(a.Min.Z, b.Min.Z));
        return (long)dx * dy * dz;
    }

    /// <summary>Horizontal overhang beyond each pallet side (0 when inside; negative coordinates contribute to -X/-Y).</summary>
    public static OverhangMeasure HorizontalOverhang(Box3 box, PalletSpec pallet) =>
        new(
            Math.Max(0, -box.Min.X),
            Math.Max(0, box.Max.X - pallet.Width),
            Math.Max(0, -box.Min.Y),
            Math.Max(0, box.Max.Y - pallet.Depth));

    public static bool ExceedsPalletBounds(Box3 box, PalletSpec pallet, int overhangToleranceMm) =>
        HorizontalOverhang(box, pallet).Exceeds(overhangToleranceMm);

    /// <summary>Millimetres by which the top exceeds the pallet MaxHeight (0 when it fits).</summary>
    public static int HeightExcess(Box3 box, PalletSpec pallet) =>
        Math.Max(0, box.Max.Z - pallet.MaxHeight);

    public static bool ExceedsHeight(Box3 box, PalletSpec pallet, int heightToleranceMm) =>
        box.Max.Z - pallet.MaxHeight > heightToleranceMm;
}

public static class OrientationGeometry
{
    public static Size3 Apply(Orientation orientation, Size3 size) => orientation switch
    {
        Orientation.WDH => size,
        Orientation.DWH => new Size3(size.Depth, size.Width, size.Height),
        Orientation.WHD => new Size3(size.Width, size.Height, size.Depth),
        Orientation.HWD => new Size3(size.Height, size.Width, size.Depth),
        Orientation.DHW => new Size3(size.Depth, size.Height, size.Width),
        Orientation.HDW => new Size3(size.Height, size.Depth, size.Width),
        _ => throw new ArgumentOutOfRangeException(nameof(orientation), orientation, "Unknown orientation."),
    };

    /// <summary>
    /// Allowed orientations in deterministic enum order with duplicate resulting dimensions removed.
    /// Duplicate enum members (for example for a cube) keep the first one in enum order.
    /// </summary>
    public static IReadOnlyList<(Orientation Orientation, Size3 Size)> DistinctAllowed(
        Size3 size,
        OrientationSet allowedOrientations)
    {
        var result = new List<(Orientation, Size3)>();
        var seen = new HashSet<Size3>();
        foreach (var orientation in allowedOrientations.Items)
        {
            var oriented = Apply(orientation, size);
            if (seen.Add(oriented))
            {
                result.Add((orientation, oriented));
            }
        }

        return result;
    }

    public static Box3 Place(Size3 itemSize, Orientation orientation, Vec3 origin) =>
        Box3.FromOriginSize(origin, Apply(orientation, itemSize));
}
