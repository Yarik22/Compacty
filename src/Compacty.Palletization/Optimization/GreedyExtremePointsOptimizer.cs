using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Deterministic greedy optimizer for the fixed item sequence. For every item it considers all pallets,
/// all allowed distinct orientations, the pallet's extreme points and wall-aligned anchors at candidate
/// height levels, filters candidates by boundaries, height, overlap, support and rules, and fixes the best
/// one by the local heuristic. Items that fit nowhere are reported as unplaced with rejection counters.
/// </summary>
public sealed class GreedyExtremePointsOptimizer : IPlacementOptimizer
{
    public const string OptimizerId = "greedy-extreme-points";

    public const string BoundsRejection = UnplacedItemFactory.BoundsRejection;
    public const string HeightRejection = UnplacedItemFactory.HeightRejection;
    public const string OverlapRejection = UnplacedItemFactory.OverlapRejection;
    public const string SupportRejection = UnplacedItemFactory.SupportRejection;
    public const string RuleRejection = UnplacedItemFactory.RuleRejection;

    private readonly ICandidateGenerator _candidateGenerator;

    public string Id => OptimizerId;

    public GreedyExtremePointsOptimizer(ICandidateGenerator? candidateGenerator = null)
    {
        _candidateGenerator = candidateGenerator ?? new ExtremePointCandidateGenerator();
    }

    public PlacementSolution Optimize(
        PalletizationProblem problem,
        RuleSet rules,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);

        var settings = problem.Settings;
        var pallets = problem.Pallets;
        var overhangTolerance = settings.Boundaries.OverhangToleranceMm;
        var heightTolerance = settings.Boundaries.HeightToleranceMm;
        var supportThreshold = settings.Support.EffectiveThreshold;
        var hasSupportThreshold = supportThreshold.Numerator > 0;

        var states = new PalletSearchState[pallets.Count];
        for (var i = 0; i < pallets.Count; i++)
        {
            states[i] = new PalletSearchState(pallets[i], overhangTolerance, heightTolerance);
        }

        // Built-in orientation and support constraints are enforced geometrically below;
        // every other placement rule is evaluated through the rule contract.
        var customRules = rules.PlacementRules
            .Where(rule => rule is not OrientationRule and not SupportRule)
            .ToArray();

        var context = new RuleContext(problem);
        var allPlacements = new List<Placement>();
        var view = new SearchLayoutView(allPlacements, states);
        var unplaced = new List<UnplacedItem>();
        var catalog = problem.Catalog;

        var candidatesEvaluated = 0;
        var candidatesAccepted = 0;
        long itemsProcessed = 0;
        var candidateOrigins = new List<Vec3>();

        for (var itemIndex = 0; itemIndex < problem.Items.Count; itemIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = problem.Items[itemIndex];
            itemsProcessed++;

            var size = catalog.GetSize(item.Id);
            var allowedOrientations = catalog.GetAllowedOrientations(item.Id);
            var orientedSizes = OrientationGeometry.DistinctAllowed(size, allowedOrientations);

            if (orientedSizes.Count == 0)
            {
                unplaced.Add(UnplacedItemFactory.NoAllowedOrientations(item));
                continue;
            }

            var itemVolume = size.Volume;
            var boundsRejections = 0;
            var heightRejections = 0;
            var overlapRejections = 0;
            var supportRejections = 0;
            var ruleRejections = 0;
            var hasBest = false;
            PlacementCandidate best = default;

            for (var palletIndex = 0; palletIndex < states.Length; palletIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var state = states[palletIndex];

                foreach (var (orientation, orientedSize) in orientedSizes)
                {
                    var baseArea = (long)orientedSize.Width * orientedSize.Depth;

                    candidateOrigins.Clear();
                    _candidateGenerator.Generate(
                        state.Pallet,
                        orientedSize,
                        overhangTolerance,
                        state.ExtremePoints,
                        state.ExtremePointSet,
                        state.ZLevels,
                        candidateOrigins);
                    foreach (var point in candidateOrigins)
                    {
                        TryCandidate(palletIndex, orientation, point, orientedSize, baseArea);
                    }
                }
            }

            if (hasBest)
            {
                var state = states[best.PalletIndex];
                var placement = new Placement(item.Id, state.Pallet.Id, best.Orientation, best.Origin);
                state.Add(new PlacedBox(item.Id, best.Box));
                allPlacements.Add(placement);
                candidatesAccepted++;
                continue;
            }

            unplaced.Add(UnplacedItemFactory.NoAdmissiblePosition(
                item,
                size,
                boundsRejections,
                heightRejections,
                overlapRejections,
                supportRejections,
                ruleRejections));

            void TryCandidate(
                int palletIndex,
                Orientation orientation,
                Vec3 origin,
                Size3 orientedSize,
                long baseArea)
            {
                candidatesEvaluated++;
                var palletState = states[palletIndex];
                var check = PlacementEvaluator.Evaluate(
                    palletState,
                    item.Id,
                    orientation,
                    origin,
                    orientedSize,
                    baseArea,
                    overhangTolerance,
                    heightTolerance,
                    supportThreshold,
                    hasSupportThreshold,
                    customRules,
                    view,
                    context);

                switch (check.Rejection)
                {
                    case CandidateRejection.None:
                        break;
                    case CandidateRejection.Bounds:
                        boundsRejections++;
                        return;
                    case CandidateRejection.Height:
                        heightRejections++;
                        return;
                    case CandidateRejection.Overlap:
                        overlapRejections++;
                        return;
                    case CandidateRejection.Support:
                        supportRejections++;
                        return;
                    case CandidateRejection.Rule:
                        ruleRejections++;
                        return;
                    default:
                        throw new InvalidOperationException($"Unknown rejection '{check.Rejection}'.");
                }

                var imbalanceAfter = SearchHeuristics.ComputeImbalanceAfter(states, palletIndex, itemVolume);

                var candidate = new PlacementCandidate
                {
                    PalletIndex = palletIndex,
                    Orientation = orientation,
                    Origin = origin,
                    Box = check.Box,
                    SupportArea = check.SupportArea,
                    BaseArea = baseArea,
                    Imbalance = imbalanceAfter,
                };

                if (!hasBest || SearchHeuristics.IsBetterGreedy(candidate, best))
                {
                    best = candidate;
                    hasBest = true;
                }
            }
        }

        return new PlacementSolution(
            allPlacements,
            unplaced,
            new OptimizationDiagnostics(candidatesEvaluated, candidatesAccepted, itemsProcessed));
    }
}
