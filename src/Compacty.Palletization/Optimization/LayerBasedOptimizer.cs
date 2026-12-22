using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Deterministic layer-based strategy. Every pallet keeps one open horizontal layer: the layer is
/// opened by its first item, accepts later items with the same base z and height not exceeding the
/// layer height, and is packed in 2D with the shared candidate generator filtered to the layer base.
/// When no open layer can accept the item, a new layer is opened above the pallet top; admissibility
/// (bounds, height, overlap, support, rules) is checked by the shared <see cref="PlacementEvaluator"/>.
/// </summary>
public sealed class LayerBasedOptimizer : IPlacementOptimizer
{
    public const string OptimizerId = "layer-based";

    public const string BoundsRejection = UnplacedItemFactory.BoundsRejection;
    public const string HeightRejection = UnplacedItemFactory.HeightRejection;
    public const string OverlapRejection = UnplacedItemFactory.OverlapRejection;
    public const string SupportRejection = UnplacedItemFactory.SupportRejection;
    public const string RuleRejection = UnplacedItemFactory.RuleRejection;

    private readonly ICandidateGenerator _candidateGenerator;

    public string Id => OptimizerId;

    public LayerBasedOptimizer(ICandidateGenerator? candidateGenerator = null)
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

        var customRules = rules.PlacementRules
            .Where(rule => rule is not OrientationRule and not SupportRule)
            .ToArray();

        var context = new RuleContext(problem);
        var catalog = problem.Catalog;
        var palletStates = new PalletLayerState[pallets.Count];
        for (var i = 0; i < pallets.Count; i++)
        {
            palletStates[i] = new PalletLayerState(pallets[i], overhangTolerance, heightTolerance);
        }

        var searchStates = palletStates.Select(p => p.State).ToArray();
        var allPlacements = new List<Placement>();
        var view = new SearchLayoutView(allPlacements, searchStates);
        var unplaced = new List<UnplacedItem>();
        var candidateOrigins = new List<Vec3>();
        var layerZLevels = new List<int>(1);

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
            LayerCandidate best = default;

            // First prefer existing open layers and first layers on unused pallets.
            for (var palletIndex = 0; palletIndex < palletStates.Length; palletIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var palletState = palletStates[palletIndex];

                foreach (var (orientation, orientedSize) in orientedSizes)
                {
                    if (palletState.HasActiveLayer)
                    {
                        if (orientedSize.Height > palletState.ActiveHeightLimit)
                        {
                            continue;
                        }

                        TryCandidates(
                            palletIndex,
                            orientation,
                            orientedSize,
                            palletState.ActiveBaseZ,
                            opensNewLayer: false);
                    }
                    else
                    {
                        TryCandidates(
                            palletIndex,
                            orientation,
                            orientedSize,
                            palletState.TopZ,
                            opensNewLayer: true);
                    }
                }
            }

            if (!hasBest)
            {
                // No open layer accepts the item: open a new layer above the pallet top.
                for (var palletIndex = 0; palletIndex < palletStates.Length; palletIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var palletState = palletStates[palletIndex];
                    if (!palletState.HasActiveLayer)
                    {
                        continue;
                    }

                    foreach (var (orientation, orientedSize) in orientedSizes)
                    {
                        TryCandidates(
                            palletIndex,
                            orientation,
                            orientedSize,
                            palletState.TopZ,
                            opensNewLayer: true);
                    }
                }
            }

            if (hasBest)
            {
                var palletState = palletStates[best.PalletIndex];
                var placement = new Placement(
                    item.Id,
                    palletState.State.Pallet.Id,
                    best.Orientation,
                    best.Origin);
                palletState.State.Add(new PlacedBox(item.Id, best.Box));
                allPlacements.Add(placement);

                if (best.OpensNewLayer)
                {
                    palletState.HasActiveLayer = true;
                    palletState.ActiveBaseZ = best.Origin.Z;
                    palletState.ActiveHeightLimit = best.Box.Height;
                }

                palletState.TopZ = Math.Max(palletState.TopZ, best.Box.MaxZ);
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

            void TryCandidates(
                int palletIndex,
                Orientation orientation,
                Size3 orientedSize,
                int baseZ,
                bool opensNewLayer)
            {
                var state = palletStates[palletIndex].State;
                var baseArea = (long)orientedSize.Width * orientedSize.Depth;

                layerZLevels.Clear();
                layerZLevels.Add(baseZ);
                candidateOrigins.Clear();
                _candidateGenerator.Generate(
                    state.Pallet,
                    orientedSize,
                    overhangTolerance,
                    state.ExtremePoints,
                    state.ExtremePointSet,
                    layerZLevels,
                    candidateOrigins);

                foreach (var point in candidateOrigins)
                {
                    if (point.Z != baseZ)
                    {
                        continue;
                    }

                    candidatesEvaluated++;
                    var check = PlacementEvaluator.Evaluate(
                        state,
                        item.Id,
                        orientation,
                        point,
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
                            continue;
                        case CandidateRejection.Height:
                            heightRejections++;
                            continue;
                        case CandidateRejection.Overlap:
                            overlapRejections++;
                            continue;
                        case CandidateRejection.Support:
                            supportRejections++;
                            continue;
                        case CandidateRejection.Rule:
                            ruleRejections++;
                            continue;
                        default:
                            throw new InvalidOperationException($"Unknown rejection '{check.Rejection}'.");
                    }

                    var fitCount = (long)(state.Pallet.Width / orientedSize.Width) *
                        (state.Pallet.Depth / orientedSize.Depth);
                    var candidate = new LayerCandidate
                    {
                        PalletIndex = palletIndex,
                        Orientation = orientation,
                        Origin = point,
                        Box = check.Box,
                        SupportArea = check.SupportArea,
                        BaseArea = baseArea,
                        Imbalance = SearchHeuristics.ComputeImbalanceAfter(searchStates, palletIndex, itemVolume),
                        FloorFitCount = fitCount,
                        OpensNewLayer = opensNewLayer,
                    };

                    if (!hasBest || IsBetterCandidate(candidate, best))
                    {
                        best = candidate;
                        hasBest = true;
                    }
                }
            }
        }

        return new PlacementSolution(
            allPlacements,
            unplaced,
            new OptimizationDiagnostics(candidatesEvaluated, candidatesAccepted, itemsProcessed));
    }

    /// <summary>
    /// Layer heuristic: lower layer base, prefer an existing open layer over opening a new one,
    /// higher support share, orientation that tiles the pallet floor with more copies, lower pallet
    /// imbalance, then deterministic pallet/y/x/orientation order.
    /// </summary>
    private static bool IsBetterCandidate(in LayerCandidate a, in LayerCandidate b)
    {
        if (a.Origin.Z != b.Origin.Z)
        {
            return a.Origin.Z < b.Origin.Z;
        }

        if (a.OpensNewLayer != b.OpensNewLayer)
        {
            return !a.OpensNewLayer;
        }

        var supportComparison = ((Int128)a.SupportArea * b.BaseArea).CompareTo((Int128)b.SupportArea * a.BaseArea);
        if (supportComparison != 0)
        {
            return supportComparison > 0;
        }

        if (a.FloorFitCount != b.FloorFitCount)
        {
            return a.FloorFitCount > b.FloorFitCount;
        }

        var imbalanceComparison = SearchHeuristics.CompareImbalance(a.Imbalance, b.Imbalance);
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

    private struct LayerCandidate
    {
        public int PalletIndex;
        public Orientation Orientation;
        public Vec3 Origin;
        public Box3 Box;
        public long SupportArea;
        public long BaseArea;
        public ImbalanceKey Imbalance;
        public long FloorFitCount;
        public bool OpensNewLayer;
    }

    private sealed class PalletLayerState
    {
        public PalletSearchState State { get; }
        public bool HasActiveLayer { get; set; }
        public int ActiveBaseZ { get; set; }
        public int ActiveHeightLimit { get; set; }
        public int TopZ { get; set; }

        public PalletLayerState(PalletSpec pallet, int overhangTolerance, int heightTolerance)
        {
            State = new PalletSearchState(pallet, overhangTolerance, heightTolerance);
        }
    }
}
