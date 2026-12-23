using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Generator based on empty maximal spaces (EMS). Each maximal empty box that can contain the
/// oriented item contributes bottom-corner origins (including pallet-aligned corners when overhang
/// tolerance is configured). When no space can contain the item, a small set of diagnostic origins
/// is still emitted so the evaluator can report rejection counters. The optimizer filters
/// candidates by bounds, height, overlap, support and rules exactly as for the extreme-point
/// generator. The stateless <see cref="ICandidateGenerator.Generate"/> overload falls back to
/// extreme-point candidates for callers that do not provide empty spaces.
/// </summary>
public sealed class EmptyMaximalSpaceCandidateGenerator : IEmptySpaceCandidateGenerator
{
    private readonly ExtremePointCandidateGenerator _fallback = new();

    public void Generate(
        PalletSpec pallet,
        Size3 orientedSize,
        int overhangToleranceMm,
        IReadOnlyList<Vec3> extremePoints,
        IReadOnlySet<Vec3> extremePointSet,
        IReadOnlyCollection<int> zLevels,
        List<Vec3> destination) =>
        _fallback.Generate(
            pallet,
            orientedSize,
            overhangToleranceMm,
            extremePoints,
            extremePointSet,
            zLevels,
            destination);

    public void Generate(
        PalletSpec pallet,
        Size3 orientedSize,
        int overhangToleranceMm,
        IReadOnlyList<Box3> emptySpaces,
        List<Vec3> destination)
    {
        ArgumentNullException.ThrowIfNull(pallet);
        ArgumentNullException.ThrowIfNull(emptySpaces);
        ArgumentNullException.ThrowIfNull(destination);
        if (overhangToleranceMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overhangToleranceMm));
        }

        HashSet<Vec3>? seen = null;
        var anyFit = false;
        foreach (var space in emptySpaces)
        {
            if (orientedSize.Width > space.Width ||
                orientedSize.Depth > space.Depth ||
                orientedSize.Height > space.Height)
            {
                continue;
            }

            anyFit = true;
            seen ??= new HashSet<Vec3>(destination);
            var xs = AxisOrigins(space.Min.X, space.Max.X, orientedSize.Width, pallet.Width);
            var ys = AxisOrigins(space.Min.Y, space.Max.Y, orientedSize.Depth, pallet.Depth);
            foreach (var x in xs)
            {
                foreach (var y in ys)
                {
                    Add(new Vec3(x, y, space.Min.Z));
                }
            }
        }

        if (!anyFit)
        {
            // No empty space can hold the item: emit a few diagnostic origins so the shared
            // evaluator reports bounds/height/overlap/support counters for Unplaced diagnostics
            // without evaluating every space on every unplaceable item.
            seen ??= new HashSet<Vec3>(destination);
            const int diagnosticSpaceLimit = 4;
            var spaceLimit = Math.Min(emptySpaces.Count, diagnosticSpaceLimit);
            for (var i = 0; i < spaceLimit; i++)
            {
                var space = emptySpaces[i];
                Add(new Vec3(space.Min.X, space.Min.Y, space.Min.Z));
                Add(new Vec3(space.Max.X - orientedSize.Width, space.Max.Y - orientedSize.Depth, space.Min.Z));
                Add(new Vec3(space.Min.X, space.Min.Y, space.Max.Z));
                Add(new Vec3(
                    space.Max.X - orientedSize.Width,
                    space.Max.Y - orientedSize.Depth,
                    space.Max.Z));
            }
        }

        void Add(Vec3 origin)
        {
            if (seen!.Add(origin))
            {
                destination.Add(origin);
            }
        }
    }

    private static List<int> AxisOrigins(int spaceMin, int spaceMax, int size, int palletExtent)
    {
        var maxOrigin = spaceMax - size;
        var values = new List<int>(4);
        AddIfInside(spaceMin);
        AddIfInside(maxOrigin);
        AddIfInside(0);
        AddIfInside(palletExtent - size);
        return values;

        void AddIfInside(int value)
        {
            if (value >= spaceMin && value <= maxOrigin && !values.Contains(value))
            {
                values.Add(value);
            }
        }
    }
}
