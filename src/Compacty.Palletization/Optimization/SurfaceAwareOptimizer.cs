using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Surface-first automatic palletizer. Internal item order is chosen by the optimizer
/// (largest base footprint first, then tallest, then input order); orientations follow
/// <see cref="AutoOrientationPolicy"/>; candidate positions are selected by exact
/// <see cref="SurfaceQuality"/> (flat top and dense stack first, height and pallet count later).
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

        var catalog = problem.Catalog;
        var orderedItems = OrderItems(problem);
        var builder = new SurfacePlacementBuilder(problem, rules, _candidateGenerator);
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

    private static List<Item> OrderItems(PalletizationProblem problem)
    {
        var indexed = new List<(Item Item, int Index, Size3 Size)>(problem.Items.Count);
        for (var i = 0; i < problem.Items.Count; i++)
        {
            var item = problem.Items[i];
            indexed.Add((item, i, problem.Catalog.GetSize(item.Id)));
        }

        indexed.Sort(static (a, b) =>
        {
            var result = ((long)b.Size.Width * b.Size.Depth)
                .CompareTo((long)a.Size.Width * a.Size.Depth);
            if (result != 0) return result;

            result = b.Size.Height.CompareTo(a.Size.Height);
            if (result != 0) return result;

            return a.Index.CompareTo(b.Index);
        });

        var result = new List<Item>(indexed.Count);
        foreach (var entry in indexed)
        {
            result.Add(entry.Item);
        }

        return result;
    }
}
