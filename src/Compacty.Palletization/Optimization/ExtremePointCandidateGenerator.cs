using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Optimization;

/// <summary>Generates the MVP's extreme points and wall-aligned anchors.</summary>
public sealed class ExtremePointCandidateGenerator : ICandidateGenerator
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
