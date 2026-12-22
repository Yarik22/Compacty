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

    public const string BoundsRejection = "bounds";
    public const string HeightRejection = "height";
    public const string OverlapRejection = "overlap";
    public const string SupportRejection = "support";
    public const string RuleRejection = "rule";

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
        var view = new SearchView(allPlacements, states);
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
                var zeroCounts = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [BoundsRejection] = 0,
                    [HeightRejection] = 0,
                    [OverlapRejection] = 0,
                    [SupportRejection] = 0,
                    [RuleRejection] = 0,
                };
                unplaced.Add(new UnplacedItem(
                    item.Id,
                    UnplacedReasonCode.NoAllowedOrientations,
                    $"Item '{item.Id}' has no allowed orientations.",
                    zeroCounts));
                continue;
            }

            var itemVolume = size.Volume;
            var boundsRejections = 0;
            var heightRejections = 0;
            var overlapRejections = 0;
            var supportRejections = 0;
            var ruleRejections = 0;
            var hasBest = false;
            Candidate best = default;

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

            var rejectionCounts = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                [BoundsRejection] = boundsRejections,
                [HeightRejection] = heightRejections,
                [OverlapRejection] = overlapRejections,
                [SupportRejection] = supportRejections,
                [RuleRejection] = ruleRejections,
            };

            unplaced.Add(new UnplacedItem(
                item.Id,
                UnplacedReasonCode.NoAdmissiblePosition,
                $"Item '{item.Id}' ({size}) has no admissible position: " +
                $"bounds={boundsRejections}, height={heightRejections}, overlap={overlapRejections}, " +
                $"support={supportRejections}, rule={ruleRejections}.",
                rejectionCounts));

            void TryCandidate(
                int palletIndex,
                Orientation orientation,
                Vec3 origin,
                Size3 orientedSize,
                long baseArea)
            {
                candidatesEvaluated++;
                var palletState = states[palletIndex];
                var pallet = palletState.Pallet;
                var box = Box3.FromOriginSize(origin, orientedSize);

                if (BoxGeometry.ExceedsPalletBounds(box, pallet, overhangTolerance))
                {
                    boundsRejections++;
                    return;
                }

                if (BoxGeometry.ExceedsHeight(box, pallet, heightTolerance))
                {
                    heightRejections++;
                    return;
                }

                var boxes = palletState.Boxes;
                for (var i = 0; i < boxes.Count; i++)
                {
                    if (BoxGeometry.Overlaps(box, boxes[i].Box))
                    {
                        overlapRejections++;
                        return;
                    }
                }

                long supportedArea;
                if (box.MinZ == 0)
                {
                    var dx = Math.Min(box.MaxX, pallet.Width) - Math.Max(box.MinX, 0);
                    var dy = Math.Min(box.MaxY, pallet.Depth) - Math.Max(box.MinY, 0);
                    supportedArea = dx > 0 && dy > 0 ? (long)dx * dy : 0;
                }
                else if (palletState.BoxesByTop.TryGetValue(box.MinZ, out var levelBoxes))
                {
                    supportedArea = SupportGeometry.SupportArea(box, pallet, levelBoxes);
                }
                else
                {
                    supportedArea = 0;
                }

                if (hasSupportThreshold &&
                    (Int128)supportedArea * supportThreshold.Denominator <
                    (Int128)supportThreshold.Numerator * baseArea)
                {
                    supportRejections++;
                    return;
                }

                if (customRules.Length > 0)
                {
                    var proposal = new PlacementProposal(item.Id, pallet.Id, orientation, origin);
                    foreach (var rule in customRules)
                    {
                        if (!rule.Evaluate(proposal, view, context).IsSatisfied)
                        {
                            ruleRejections++;
                            return;
                        }
                    }
                }

                var imbalanceAfter = ComputeImbalanceAfter(palletIndex, itemVolume, states);

                var candidate = new Candidate
                {
                    PalletIndex = palletIndex,
                    Orientation = orientation,
                    Origin = origin,
                    Box = box,
                    SupportArea = supportedArea,
                    BaseArea = baseArea,
                    Imbalance = imbalanceAfter,
                };

                if (!hasBest || IsBetter(candidate, best))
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

    /// <summary>
    /// Local heuristic: larger support share, lower z, lower pallet imbalance after placement,
    /// then deterministic bottom-left fill order by pallet, y, x and orientation.
    /// </summary>
    private static bool IsBetter(in Candidate a, in Candidate b)
    {
        var supportComparison = ((Int128)a.SupportArea * b.BaseArea).CompareTo((Int128)b.SupportArea * a.BaseArea);
        if (supportComparison != 0)
        {
            return supportComparison > 0;
        }

        if (a.Origin.Z != b.Origin.Z)
        {
            return a.Origin.Z < b.Origin.Z;
        }

        var imbalanceComparison = CompareImbalance(a.Imbalance, b.Imbalance);
        if (imbalanceComparison != 0)
        {
            return imbalanceComparison < 0;
        }

        if (a.PalletIndex != b.PalletIndex)
        {
            return a.PalletIndex < b.PalletIndex;
        }

        if (a.Origin.Y != b.Origin.Y)
        {
            return a.Origin.Y < b.Origin.Y;
        }

        if (a.Origin.X != b.Origin.X)
        {
            return a.Origin.X < b.Origin.X;
        }

        return (int)a.Orientation < (int)b.Orientation;
    }

    /// <summary>
    /// Imbalance of occupancy shares after hypothetically adding the item volume to the chosen pallet.
    /// Every pallet participates (an empty pallet has share 0), so the local heuristic spreads items
    /// across pallets and uses all passed pallets. The final evaluation still excludes empty pallets.
    /// </summary>
    private static ImbalanceKey ComputeImbalanceAfter(int chosenIndex, long addedVolume, PalletSearchState[] states)
    {
        var firstVolume = states[0].OccupiedVolume + (chosenIndex == 0 ? addedVolume : 0);
        var firstPalletVolume = states[0].Pallet.PalletVolume;
        long maxV = firstVolume, maxP = firstPalletVolume;
        long minV = firstVolume, minP = firstPalletVolume;

        for (var k = 1; k < states.Length; k++)
        {
            var volume = states[k].OccupiedVolume + (chosenIndex == k ? addedVolume : 0);
            var palletVolume = states[k].Pallet.PalletVolume;

            if ((Int128)volume * maxP > (Int128)maxV * palletVolume)
            {
                maxV = volume;
                maxP = palletVolume;
            }

            if ((Int128)volume * minP < (Int128)minV * palletVolume)
            {
                minV = volume;
                minP = palletVolume;
            }
        }

        var numerator = (Int128)maxV * minP - (Int128)minV * maxP;
        var denominator = (Int128)maxP * minP;
        return new ImbalanceKey(numerator, denominator);
    }

    private static int CompareImbalance(in ImbalanceKey a, in ImbalanceKey b)
    {
        var left = a.Numerator * b.Denominator;
        var right = b.Numerator * a.Denominator;
        return left.CompareTo(right);
    }

    private readonly struct ImbalanceKey
    {
        public readonly Int128 Numerator;
        public readonly Int128 Denominator;

        public ImbalanceKey(Int128 numerator, Int128 denominator)
        {
            Numerator = numerator;
            Denominator = denominator;
        }
    }

    private struct Candidate
    {
        public int PalletIndex;
        public Orientation Orientation;
        public Vec3 Origin;
        public Box3 Box;
        public long SupportArea;
        public long BaseArea;
        public ImbalanceKey Imbalance;
    }

    private sealed class SearchView : ILayoutView
    {
        private readonly List<Placement> _placements;
        private readonly PalletSearchState[] _states;

        public IReadOnlyList<Placement> Placements => _placements;

        public SearchView(List<Placement> placements, PalletSearchState[] states)
        {
            _placements = placements;
            _states = states;
        }

        public IReadOnlyList<PlacedBox> GetPlacedBoxes(PalletId palletId)
        {
            foreach (var state in _states)
            {
                if (state.Pallet.Id == palletId)
                {
                    return state.Boxes;
                }
            }

            return Array.Empty<PlacedBox>();
        }
    }

}
