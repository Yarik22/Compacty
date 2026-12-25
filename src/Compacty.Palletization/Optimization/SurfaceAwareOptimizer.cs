using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

internal enum SurfaceItemOrder
{
    FootprintHeightDesc,
    HeightFootprintDesc,
    FootprintHeightAsc,
    VolumeDesc,
    InputOrder,
}

internal enum SurfaceObjective
{
    DropFirst,
    TopDeviationFirst,
    DensityFirst,
    LowestLayerDrop,
    LowestLayerTop,
    LowestLayerDensity,
    HeightFirst,
    HeightTopFirst,
    FinalQuality,
}

internal readonly record struct SurfaceRunOptions(
    SurfaceItemOrder ItemOrder,
    SurfaceObjective Objective,
    bool ReverseX = false,
    bool ReverseY = false,
    bool ReverseOrientation = false,
    int MaxExactCandidates = 16,
    int MinPalletIndex = 0);

/// <summary>
/// Surface-first automatic palletizer. The optimizer chooses its own internal item order and runs
/// a deterministic portfolio of constructive variants; each variant places items with
/// <see cref="AutoOrientationPolicy"/> and selects admissible candidates by exact
/// <see cref="SurfaceQuality"/>. The best completed layout wins by: placed items, flat top
/// (max drop and depression area), lateral gaps, fill, pallet count and height.
/// </summary>
public sealed class SurfaceAwareOptimizer : IPlacementOptimizer
{
    public const string OptimizerId = "surface-aware";

    private readonly ICandidateGenerator _candidateGenerator;

    public SurfaceAwareOptimizer(ICandidateGenerator? candidateGenerator = null)
    {
        _candidateGenerator = candidateGenerator ?? new EmptyMaximalSpaceCandidateGenerator();
    }

    public string Id => OptimizerId;
    public ICandidateGenerator CandidateGenerator => _candidateGenerator;

    public PlacementSolution Optimize(
        PalletizationProblem problem,
        RuleSet rules,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);
        cancellationToken.ThrowIfCancellationRequested();

        PlacementSolution? bestSolution = null;
        SurfaceQualityReport? bestQuality = null;
        foreach (var options in PortfolioRuns())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var solution = Run(problem, rules, options, _candidateGenerator, cancellationToken);
            var quality = EvaluateSolution(problem, solution);
            if (bestSolution is null ||
                CompareSolutions(solution, quality, bestSolution, bestQuality!) < 0)
            {
                bestSolution = solution;
                bestQuality = quality;
            }
        }

        var columnSolution = SurfaceColumnPlanner.TryBuild(problem, rules, _candidateGenerator, cancellationToken);
        if (columnSolution is not null)
        {
            var columnQuality = EvaluateSolution(problem, columnSolution);
            if (CompareSolutions(columnSolution, columnQuality, bestSolution!, bestQuality!) < 0)
            {
                bestSolution = columnSolution;
                bestQuality = columnQuality;
            }
        }

        var improved = new SurfaceLocalSearch(problem, rules, _candidateGenerator)
            .Improve(bestSolution!, cancellationToken);
        return improved;
    }

    internal static SurfaceRunOptions[] PortfolioRuns() => new[]
    {
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.DropFirst),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.DropFirst),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightAsc, SurfaceObjective.DropFirst),
        new SurfaceRunOptions(SurfaceItemOrder.VolumeDesc, SurfaceObjective.DropFirst),
        new SurfaceRunOptions(SurfaceItemOrder.InputOrder, SurfaceObjective.DropFirst),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.TopDeviationFirst),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.TopDeviationFirst),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.DensityFirst),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.DropFirst, ReverseX: true),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.DropFirst, ReverseY: true),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.LowestLayerDrop),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.LowestLayerDrop),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.LowestLayerTop),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.LowestLayerTop),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.LowestLayerDensity),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.LowestLayerDensity),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.HeightFirst),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.HeightFirst),
        new SurfaceRunOptions(SurfaceItemOrder.VolumeDesc, SurfaceObjective.HeightFirst),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightAsc, SurfaceObjective.HeightFirst),
        new SurfaceRunOptions(SurfaceItemOrder.InputOrder, SurfaceObjective.HeightFirst),
        new SurfaceRunOptions(SurfaceItemOrder.HeightFootprintDesc, SurfaceObjective.HeightTopFirst),
        new SurfaceRunOptions(SurfaceItemOrder.FootprintHeightDesc, SurfaceObjective.HeightTopFirst),
    };

    internal static PlacementSolution Run(
        PalletizationProblem problem,
        RuleSet rules,
        SurfaceRunOptions options,
        ICandidateGenerator candidateGenerator,
        CancellationToken cancellationToken)
    {
        var catalog = problem.Catalog;
        var orderedItems = OrderItems(problem, options);
        var builder = new SurfacePlacementBuilder(problem, rules, candidateGenerator, options);
        var unplaced = new List<UnplacedItem>();
        var candidatesEvaluated = 0;
        long itemsProcessed = 0;

        foreach (var item in orderedItems)
        {
            cancellationToken.ThrowIfCancellationRequested();
            itemsProcessed++;
            var size = catalog.GetSize(item.Id);
            var autoOrientations = AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id);
            var orientedSizes = OrientationGeometry.DistinctAllowed(size, autoOrientations);
            if (orientedSizes.Count == 0)
            {
                unplaced.Add(UnplacedItemFactory.NoAllowedOrientations(item));
                continue;
            }

            var rejections = new CandidateRejectionCounter();
            if (!builder.TryPlace(
                    item,
                    orientedSizes,
                    ref rejections,
                    ref candidatesEvaluated,
                    out _))
            {
                unplaced.Add(rejections.ToUnplacedItem(item, size));
            }
        }

        return new PlacementSolution(
            builder.Placements,
            unplaced,
            new OptimizationDiagnostics(
                candidatesEvaluated,
                builder.Placements.Count,
                itemsProcessed));
    }

    private static List<Item> OrderItems(PalletizationProblem problem, SurfaceRunOptions options)
    {
        var order = options.ItemOrder;
        var indexed = new List<(Item Item, int Index, Size3 Size)>(problem.Items.Count);
        for (var i = 0; i < problem.Items.Count; i++)
        {
            var item = problem.Items[i];
            indexed.Add((item, i, problem.Catalog.GetSize(item.Id)));
        }

        indexed.Sort((a, b) =>
        {
            var footprintA = (long)a.Size.Width * a.Size.Depth;
            var footprintB = (long)b.Size.Width * b.Size.Depth;
            int result;
            switch (order)
            {
                case SurfaceItemOrder.HeightFootprintDesc:
                    result = b.Size.Height.CompareTo(a.Size.Height);
                    if (result != 0) return result;
                    result = footprintB.CompareTo(footprintA);
                    if (result != 0) return result;
                    break;
                case SurfaceItemOrder.FootprintHeightAsc:
                    result = footprintB.CompareTo(footprintA);
                    if (result != 0) return result;
                    result = a.Size.Height.CompareTo(b.Size.Height);
                    if (result != 0) return result;
                    break;
                case SurfaceItemOrder.VolumeDesc:
                    result = b.Size.Volume.CompareTo(a.Size.Volume);
                    if (result != 0) return result;
                    result = footprintB.CompareTo(footprintA);
                    if (result != 0) return result;
                    break;
                case SurfaceItemOrder.InputOrder:
                    return a.Index.CompareTo(b.Index);
                default:
                    result = footprintB.CompareTo(footprintA);
                    if (result != 0) return result;
                    result = b.Size.Height.CompareTo(a.Size.Height);
                    if (result != 0) return result;
                    break;
            }

            return a.Index.CompareTo(b.Index);
        });

        var result = new List<Item>(indexed.Count);
        foreach (var entry in indexed)
        {
            result.Add(entry.Item);
        }

        return result;
    }

    internal static SurfaceQualityReport EvaluateSolution(
        PalletizationProblem problem,
        PlacementSolution solution)
    {
        var boxesByPallet = new Box3[problem.Pallets.Count][];
        for (var i = 0; i < boxesByPallet.Length; i++)
        {
            boxesByPallet[i] = Array.Empty<Box3>();
        }

        var lists = new List<Box3>[problem.Pallets.Count];
        for (var i = 0; i < lists.Length; i++)
        {
            lists[i] = new List<Box3>();
        }

        var palletIndex = new Dictionary<PalletId, int>();
        for (var i = 0; i < problem.Pallets.Count; i++)
        {
            palletIndex[problem.Pallets[i].Id] = i;
        }

        foreach (var placement in solution.Placements)
        {
            if (!palletIndex.TryGetValue(placement.PalletId, out var index))
            {
                continue;
            }

            var size = problem.Catalog.GetSize(placement.ItemId);
            lists[index].Add(OrientationGeometry.Place(size, placement.Orientation, placement.Origin));
        }

        for (var i = 0; i < lists.Length; i++)
        {
            boxesByPallet[i] = lists[i].ToArray();
        }

        return SurfaceQuality.Evaluate(
            problem.Pallets,
            boxesByPallet,
            SurfaceQuality.DefaultTopEpsilonMm,
            SurfaceQuality.DefaultDeepDepressionMm);
    }

    private static int CompareSolutions(
        PlacementSolution left,
        SurfaceQualityReport leftQuality,
        PlacementSolution right,
        SurfaceQualityReport rightQuality)
    {
        var result = right.Placements.Count.CompareTo(left.Placements.Count);
        if (result != 0) return result;

        result = CompareQuality(leftQuality, rightQuality);
        if (result != 0) return result;

        return CompareTieBreak(left, right);
    }

    internal static int CompareQuality(SurfaceQualityReport leftQuality, SurfaceQualityReport rightQuality)
    {
        var leftDeepExcess = Math.Max(0, leftQuality.MaxDropMm - SurfaceQuality.DefaultDeepDepressionMm);
        var rightDeepExcess = Math.Max(0, rightQuality.MaxDropMm - SurfaceQuality.DefaultDeepDepressionMm);
        var result = leftDeepExcess.CompareTo(rightDeepExcess);
        if (result != 0) return result;

        result = leftQuality.WorstDeepDepressionRatio.CompareTo(rightQuality.WorstDeepDepressionRatio);
        if (result != 0) return result;

        result = leftQuality.WorstTopDeviation.CompareTo(rightQuality.WorstTopDeviation);
        if (result != 0) return result;

        result = leftQuality.MaxDropMm.CompareTo(rightQuality.MaxDropMm);
        if (result != 0) return result;

        result = leftQuality.LateralGapRatio.CompareTo(rightQuality.LateralGapRatio);
        if (result != 0) return result;

        result = rightQuality.Fill.CompareTo(leftQuality.Fill);
        if (result != 0) return result;

        result = leftQuality.UsedPalletCount.CompareTo(rightQuality.UsedPalletCount);
        if (result != 0) return result;

        return leftQuality.MaxTopHeightMm.CompareTo(rightQuality.MaxTopHeightMm);
    }

    private static int CompareTieBreak(PlacementSolution left, PlacementSolution right)
    {
        var count = Math.Min(left.Placements.Count, right.Placements.Count);
        for (var i = 0; i < count; i++)
        {
            var a = left.Placements[i];
            var b = right.Placements[i];
            var result = string.CompareOrdinal(a.ItemId.Value, b.ItemId.Value);
            if (result != 0) return result;
            result = string.CompareOrdinal(a.PalletId.Value, b.PalletId.Value);
            if (result != 0) return result;
            result = ((int)a.Orientation).CompareTo((int)b.Orientation);
            if (result != 0) return result;
            result = a.Origin.Z.CompareTo(b.Origin.Z);
            if (result != 0) return result;
            result = a.Origin.Y.CompareTo(b.Origin.Y);
            if (result != 0) return result;
            result = a.Origin.X.CompareTo(b.Origin.X);
            if (result != 0) return result;
        }

        return left.Placements.Count.CompareTo(right.Placements.Count);
    }
}
