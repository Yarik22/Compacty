using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Optimization;

internal static class CandidateOrigins
{
    public static void Generate(
        ICandidateGenerator generator,
        bool useBoxAnchors,
        PalletSearchState state,
        Size3 orientedSize,
        int overhangTolerance,
        IReadOnlyCollection<int> zLevels,
        List<Vec3> destination)
    {
        destination.Clear();
        if (generator is IEmptySpaceCandidateGenerator emptySpaceGenerator)
        {
            emptySpaceGenerator.Generate(
                state.Pallet,
                orientedSize,
                overhangTolerance,
                state.EmptySpaces,
                destination);
            return;
        }

        if (useBoxAnchors && generator is IBoxAwareCandidateGenerator boxAwareGenerator)
        {
            boxAwareGenerator.Generate(
                state.Pallet,
                orientedSize,
                overhangTolerance,
                state.ExtremePoints,
                state.ExtremePointSet,
                zLevels,
                state.Boxes,
                destination);
            return;
        }

        generator.Generate(
            state.Pallet,
            orientedSize,
            overhangTolerance,
            state.ExtremePoints,
            state.ExtremePointSet,
            zLevels,
            destination);
    }
}
