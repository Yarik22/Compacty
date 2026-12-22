using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Optimization;

internal static class UnplacedItemFactory
{
    public const string BoundsRejection = "bounds";
    public const string HeightRejection = "height";
    public const string OverlapRejection = "overlap";
    public const string SupportRejection = "support";
    public const string RuleRejection = "rule";

    public static UnplacedItem NoAllowedOrientations(Item item) =>
        new(
            item.Id,
            UnplacedReasonCode.NoAllowedOrientations,
            $"Item '{item.Id}' has no allowed orientations.",
            CreateRejectionCounts(0, 0, 0, 0, 0));

    public static UnplacedItem NoAdmissiblePosition(
        Item item,
        Size3 size,
        int bounds,
        int height,
        int overlap,
        int support,
        int rule) =>
        new(
            item.Id,
            UnplacedReasonCode.NoAdmissiblePosition,
            $"Item '{item.Id}' ({size}) has no admissible position: " +
            $"bounds={bounds}, height={height}, overlap={overlap}, support={support}, rule={rule}.",
            CreateRejectionCounts(bounds, height, overlap, support, rule));

    private static Dictionary<string, int> CreateRejectionCounts(
        int bounds,
        int height,
        int overlap,
        int support,
        int rule) =>
        new(StringComparer.Ordinal)
        {
            [BoundsRejection] = bounds,
            [HeightRejection] = height,
            [OverlapRejection] = overlap,
            [SupportRejection] = support,
            [RuleRejection] = rule,
        };
}
