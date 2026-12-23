using Compacty.Palletization.Domain;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>Generates the MVP's extreme points, wall-aligned anchors and optional box-top anchors.</summary>
public sealed class ExtremePointCandidateGenerator : IBoxAwareCandidateGenerator
{
    public void Generate(
        PalletSpec pallet,
        Size3 orientedSize,
        int overhangToleranceMm,
        IReadOnlyList<Vec3> extremePoints,
        IReadOnlySet<Vec3> extremePointSet,
        IReadOnlyCollection<int> zLevels,
        List<Vec3> destination)
    {
        ArgumentNullException.ThrowIfNull(pallet);
        ArgumentNullException.ThrowIfNull(extremePoints);
        ArgumentNullException.ThrowIfNull(extremePointSet);
        ArgumentNullException.ThrowIfNull(zLevels);
        ArgumentNullException.ThrowIfNull(destination);
        if (overhangToleranceMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overhangToleranceMm));
        }

        foreach (var point in extremePoints)
        {
            destination.Add(point);
        }

        var xAnchors = BuildWallAnchors(pallet.Width, orientedSize.Width, overhangToleranceMm);
        if (xAnchors.Length == 0)
        {
            return;
        }

        var yAnchors = BuildWallAnchors(pallet.Depth, orientedSize.Depth, overhangToleranceMm);
        if (yAnchors.Length == 0)
        {
            return;
        }

        foreach (var z in zLevels)
        {
            foreach (var y in yAnchors)
            {
                foreach (var x in xAnchors)
                {
                    var anchor = new Vec3(x, y, z);
                    if (!extremePointSet.Contains(anchor))
                    {
                        destination.Add(anchor);
                    }
                }
            }
        }
    }

    public void Generate(
        PalletSpec pallet,
        Size3 orientedSize,
        int overhangToleranceMm,
        IReadOnlyList<Vec3> extremePoints,
        IReadOnlySet<Vec3> extremePointSet,
        IReadOnlyCollection<int> zLevels,
        IReadOnlyList<PlacedBox> placedBoxes,
        List<Vec3> destination)
    {
        ArgumentNullException.ThrowIfNull(placedBoxes);
        Generate(
            pallet,
            orientedSize,
            overhangToleranceMm,
            extremePoints,
            extremePointSet,
            zLevels,
            destination);

        if (placedBoxes.Count == 0)
        {
            return;
        }

        var minX = -overhangToleranceMm;
        var maxX = pallet.Width + overhangToleranceMm - orientedSize.Width;
        var minY = -overhangToleranceMm;
        var maxY = pallet.Depth + overhangToleranceMm - orientedSize.Depth;
        HashSet<Vec3>? seen = null;

        void Add(int x, int y, int z)
        {
            if (x < minX || x > maxX || y < minY || y > maxY || z < 0)
            {
                return;
            }

            var point = new Vec3(x, y, z);
            if (seen is null)
            {
                seen = new HashSet<Vec3>(destination);
            }

            if (seen.Add(point))
            {
                destination.Add(point);
            }
        }

        foreach (var placed in placedBoxes)
        {
            var box = placed.Box;
            // Top-surface anchors: align the new box to any corner of an existing box top.
            Add(box.MinX, box.MinY, box.MaxZ);
            Add(box.MaxX - orientedSize.Width, box.MinY, box.MaxZ);
            Add(box.MinX, box.MaxY - orientedSize.Depth, box.MaxZ);
            Add(box.MaxX - orientedSize.Width, box.MaxY - orientedSize.Depth, box.MaxZ);
        }
    }

    private static int[] BuildWallAnchors(int extent, int size, int tolerance)
    {
        var min = -tolerance;
        var max = extent + tolerance - size;
        if (min > max)
        {
            return Array.Empty<int>();
        }

        var values = new List<int>(4);
        ReadOnlySpan<int> raw = stackalloc int[] { 0, -tolerance, extent + tolerance - size, extent - size };
        foreach (var value in raw)
        {
            if (value >= min && value <= max && !values.Contains(value))
            {
                values.Add(value);
            }
        }

        values.Sort();
        return values.ToArray();
    }
}
