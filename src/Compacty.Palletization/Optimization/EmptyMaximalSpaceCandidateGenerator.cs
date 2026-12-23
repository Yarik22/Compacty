using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Generator based on empty maximal spaces (EMS). Each maximal empty box contributes the bottom
/// corners where the oriented item fits (up to four origins per space); the optimizer filters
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
        foreach (var space in emptySpaces)
        {
            if (orientedSize.Width > space.Width ||
                orientedSize.Depth > space.Depth ||
                orientedSize.Height > space.Height)
            {
                continue;
            }

            seen ??= new HashSet<Vec3>(destination);
            Add(new Vec3(space.Min.X, space.Min.Y, space.Min.Z));
            Add(new Vec3(space.Max.X - orientedSize.Width, space.Min.Y, space.Min.Z));
            Add(new Vec3(space.Min.X, space.Max.Y - orientedSize.Depth, space.Min.Z));
            Add(new Vec3(space.Max.X - orientedSize.Width, space.Max.Y - orientedSize.Depth, space.Min.Z));

            void Add(Vec3 origin)
            {
                if (seen!.Add(origin))
                {
                    destination.Add(origin);
                }
            }
        }
    }
}
