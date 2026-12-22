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

    public string Id => OptimizerId;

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

        var states = new PalletState[pallets.Count];
        for (var i = 0; i < pallets.Count; i++)
        {
            states[i] = new PalletState(pallets[i], overhangTolerance, heightTolerance);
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

                    foreach (var point in state.ExtremePoints)
                    {
                        TryCandidate(palletIndex, orientation, point, orientedSize, baseArea);
                    }

                    var xAnchors = BuildWallAnchors(state.Pallet.Width, orientedSize.Width, overhangTolerance);
                    if (xAnchors.Length == 0)
                    {
                        continue;
                    }

                    var yAnchors = BuildWallAnchors(state.Pallet.Depth, orientedSize.Depth, overhangTolerance);
                    if (yAnchors.Length == 0)
                    {
                        continue;
                    }

                    foreach (var z in state.ZLevels)
                    {
                        foreach (var y in yAnchors)
                        {
                            foreach (var x in xAnchors)
                            {
                                var anchor = new Vec3(x, y, z);
                                if (state.ExtremePointSet.Contains(anchor))
                                {
                                    continue;
                                }

                                TryCandidate(palletIndex, orientation, anchor, orientedSize, baseArea);
                            }
                        }
                    }
                }
            }

            if (hasBest)
            {
                var state = states[best.PalletIndex];
                var placement = new Placement(item.Id, state.Pallet.Id, best.Orientation, best.Origin);
                state.Add(placement, new PlacedBox(item.Id, best.Box));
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

    /// <summary>
    /// Imbalance of occupancy shares after hypothetically adding the item volume to the chosen pallet.
    /// Every pallet participates (an empty pallet has share 0), so the local heuristic spreads items
    /// across pallets and uses all passed pallets. The final evaluation still excludes empty pallets.
    /// </summary>
    private static ImbalanceKey ComputeImbalanceAfter(int chosenIndex, long addedVolume, PalletState[] states)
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
        private readonly PalletState[] _states;

        public IReadOnlyList<Placement> Placements => _placements;

        public SearchView(List<Placement> placements, PalletState[] states)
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

    /// <summary>Incremental state of one pallet during the greedy search.</summary>
    private sealed class PalletState
    {
        private readonly int _overhangTolerance;
        private readonly int _heightTolerance;

        public PalletSpec Pallet { get; }
        public List<PlacedBox> Boxes { get; } = new();
        public List<Vec3> ExtremePoints { get; } = new() { Vec3.Zero };
        public HashSet<Vec3> ExtremePointSet { get; } = new() { Vec3.Zero };
        public Dictionary<int, List<Box3>> BoxesByTop { get; } = new();
        public SortedSet<int> ZLevels { get; } = new() { 0 };

        public long OccupiedVolume { get; private set; }

        public PalletState(PalletSpec pallet, int overhangTolerance, int heightTolerance)
        {
            Pallet = pallet;
            _overhangTolerance = overhangTolerance;
            _heightTolerance = heightTolerance;
        }

        public void Add(Placement placement, PlacedBox placedBox)
        {
            Boxes.Add(placedBox);
            var box = placedBox.Box;
            OccupiedVolume += ((long)box.Width * box.Depth) * box.Height;

            if (!BoxesByTop.TryGetValue(box.MaxZ, out var levelBoxes))
            {
                levelBoxes = new List<Box3>();
                BoxesByTop[box.MaxZ] = levelBoxes;
            }

            levelBoxes.Add(box);
            ZLevels.Add(box.MaxZ);

            // Only the newly placed box can turn a previously valid extreme point into an interior point.
            for (var i = ExtremePoints.Count - 1; i >= 0; i--)
            {
                var point = ExtremePoints[i];
                if (IsStrictlyInside(point, box))
                {
                    ExtremePoints.RemoveAt(i);
                    ExtremePointSet.Remove(point);
                }
            }

            AddExtremePoint(new Vec3(box.MaxX, box.MinY, box.MinZ));
            AddExtremePoint(new Vec3(box.MinX, box.MaxY, box.MinZ));
            AddExtremePoint(new Vec3(box.MinX, box.MinY, box.MaxZ));
        }

        private void AddExtremePoint(Vec3 point)
        {
            if (point.X < -_overhangTolerance || point.X > Pallet.Width + _overhangTolerance)
            {
                return;
            }

            if (point.Y < -_overhangTolerance || point.Y > Pallet.Depth + _overhangTolerance)
            {
                return;
            }

            if (point.Z < 0 || point.Z > Pallet.MaxHeight + _heightTolerance)
            {
                return;
            }

            foreach (var placedBox in Boxes)
            {
                if (IsStrictlyInside(point, placedBox.Box))
                {
                    return;
                }
            }

            if (ExtremePointSet.Add(point))
            {
                ExtremePoints.Add(point);
            }
        }

        private static bool IsStrictlyInside(Vec3 point, Box3 box) =>
            box.Min.X < point.X && point.X < box.Max.X &&
            box.Min.Y < point.Y && point.Y < box.Max.Y &&
            box.Min.Z < point.Z && point.Z < box.Max.Z;
    }
}
