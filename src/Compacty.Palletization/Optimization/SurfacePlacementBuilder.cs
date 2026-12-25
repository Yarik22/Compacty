using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// One constructive pass for the surface-aware optimizer. Items are supplied in the optimizer's
/// internal order; for each item the builder enumerates admissible EMS/EP candidates, shortlists
/// candidates with a cheap top-height/contact key, and picks the one with the best exact
/// <see cref="SurfaceQuality"/> report. Placement constraints are checked by the shared
/// <see cref="PlacementEvaluator"/> and all rules except the built-in orientation/support checks
/// that are already enforced geometrically.
/// </summary>
internal sealed class SurfacePlacementBuilder
{
    private const int MaxExactCandidates = 16;

    private readonly PalletizationProblem _problem;
    private readonly ICandidateGenerator _candidateGenerator;
    private readonly IPlacementRule[] _customRules;
    private readonly RuleContext _context;
    private readonly PalletSearchState[] _states;
    private readonly List<Placement> _placements = new();
    private readonly SearchLayoutView _view;
    private readonly List<Vec3> _origins = new();
    private readonly SurfaceRunOptions _options;

    public SurfacePlacementBuilder(
        PalletizationProblem problem,
        RuleSet rules,
        ICandidateGenerator candidateGenerator,
        SurfaceRunOptions options,
        IReadOnlyList<Placement>? seedPlacements = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(candidateGenerator);

        _problem = problem;
        _candidateGenerator = candidateGenerator;
        _options = options;
        _customRules = rules.PlacementRules
            .Where(rule => rule is not OrientationRule and not SupportRule)
            .ToArray();
        _context = new RuleContext(problem);

        var settings = problem.Settings;
        var overhang = settings.Boundaries.OverhangToleranceMm;
        var heightTolerance = settings.Boundaries.HeightToleranceMm;
        var trackEmptySpaces = candidateGenerator is IEmptySpaceCandidateGenerator;
        _states = new PalletSearchState[problem.Pallets.Count];
        for (var i = 0; i < _states.Length; i++)
        {
            _states[i] = new PalletSearchState(
                problem.Pallets[i],
                overhang,
                heightTolerance,
                trackEmptySpaces);
        }

        _view = new SearchLayoutView(_placements, _states);
        if (seedPlacements is not null)
        {
            foreach (var placement in seedPlacements)
            {
                var state = _states.FirstOrDefault(s => s.Pallet.Id == placement.PalletId);
                if (state is null)
                {
                    throw new ArgumentException(
                        $"Seed placement references unknown pallet '{placement.PalletId}'.",
                        nameof(seedPlacements));
                }

                var size = _problem.Catalog.GetSize(placement.ItemId);
                var box = OrientationGeometry.Place(size, placement.Orientation, placement.Origin);
                state.Add(new PlacedBox(placement.ItemId, box));
                _placements.Add(placement);
            }
        }
    }

    public IReadOnlyList<Placement> Placements => _placements;

    public SurfaceQualityReport EvaluateCurrentQuality()
    {
        var boxesByPallet = new Box3[_states.Length][];
        for (var palletIndex = 0; palletIndex < _states.Length; palletIndex++)
        {
            var state = _states[palletIndex];
            var boxes = new Box3[state.Boxes.Count];
            for (var i = 0; i < state.Boxes.Count; i++)
            {
                boxes[i] = state.Boxes[i].Box;
            }

            boxesByPallet[palletIndex] = boxes;
        }

        return SurfaceQuality.Evaluate(
            _problem.Pallets,
            boxesByPallet,
            SurfaceQuality.DefaultTopEpsilonMm,
            SurfaceQuality.DefaultDeepDepressionMm);
    }

    public bool TryPlace(
        Item item,
        IReadOnlyList<(Orientation Orientation, Size3 Size)> orientedSizes,
        ref CandidateRejectionCounter rejections,
        ref int candidatesEvaluated,
        out Placement placement)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(orientedSizes);

        placement = default!;
        var settings = _problem.Settings;
        var overhang = settings.Boundaries.OverhangToleranceMm;
        var heightTolerance = settings.Boundaries.HeightToleranceMm;
        var supportThreshold = settings.Support.EffectiveThreshold;
        var hasSupportThreshold = supportThreshold.Numerator > 0;
        var useBoxAnchors = _candidateGenerator is IBoxAwareCandidateGenerator;

        var candidates = new List<SurfaceCandidate>();
        long sequence = 0;
        for (var palletIndex = _options.MinPalletIndex; palletIndex < _states.Length; palletIndex++)
        {
            var state = _states[palletIndex];
            foreach (var (orientation, orientedSize) in orientedSizes)
            {
                var baseArea = (long)orientedSize.Width * orientedSize.Depth;
                CandidateOrigins.Generate(
                    _candidateGenerator,
                    useBoxAnchors,
                    state,
                    orientedSize,
                    overhang,
                    state.ZLevels,
                    _origins);

                foreach (var origin in _origins)
                {
                    candidatesEvaluated++;
                    var check = PlacementEvaluator.Evaluate(
                        state,
                        item.Id,
                        orientation,
                        origin,
                        orientedSize,
                        baseArea,
                        overhang,
                        heightTolerance,
                        supportThreshold,
                        hasSupportThreshold,
                        _customRules,
                        _view,
                        _context);

                    if (!rejections.Record(check.Rejection))
                    {
                        continue;
                    }

                    candidates.Add(new SurfaceCandidate(
                        palletIndex,
                        orientation,
                        origin,
                        check.Box,
                        SearchHeuristics.ComputeContactArea(check.Box, state),
                        sequence++));
                }
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        candidates.Sort((a, b) => CompareCheapCandidates(a, b, _options));
        var take = Math.Min(_options.MaxExactCandidates, candidates.Count);
        var evaluation = new CandidateEvaluationCache(_states);
        var selected = candidates[0];
        var selectedQuality = EvaluateCandidate(candidates[0], evaluation);
        for (var i = 1; i < take; i++)
        {
            var candidate = candidates[i];
            var quality = EvaluateCandidate(candidate, evaluation);
            if (CompareExactQuality(candidate, quality, selected, selectedQuality, _options) < 0)
            {
                selected = candidate;
                selectedQuality = quality;
            }
        }

        var selectedState = _states[selected.PalletIndex];
        placement = new Placement(
            item.Id,
            selectedState.Pallet.Id,
            selected.Orientation,
            selected.Origin);
        selectedState.Add(new PlacedBox(item.Id, selected.Box));
        _placements.Add(placement);
        return true;
    }

    private SurfaceQualityReport EvaluateCandidate(
        in SurfaceCandidate candidate,
        CandidateEvaluationCache cache)
    {
        var palletIndex = candidate.PalletIndex;
        var state = _states[palletIndex];
        var buffer = cache.Buffers[palletIndex];
        var count = state.Boxes.Count;
        buffer[count] = candidate.Box;
        var changedMetrics = SurfaceQuality.EvaluatePallet(
            state.Pallet,
            buffer,
            count + 1,
            SurfaceQuality.DefaultTopEpsilonMm,
            SurfaceQuality.DefaultDeepDepressionMm);
        var metrics = cache.Metrics;
        for (var p = 0; p < metrics.Length; p++)
        {
            metrics[p] = p == palletIndex ? changedMetrics : cache.BaseMetrics[p];
        }

        return SurfaceQuality.Combine(_problem.Pallets, metrics);
    }

    private sealed class CandidateEvaluationCache
    {
        public Box3[][] Buffers { get; }
        public PalletSurfaceMetrics?[] BaseMetrics { get; }
        public PalletSurfaceMetrics?[] Metrics { get; }

        public CandidateEvaluationCache(PalletSearchState[] states)
        {
            Buffers = new Box3[states.Length][];
            BaseMetrics = new PalletSurfaceMetrics?[states.Length];
            Metrics = new PalletSurfaceMetrics?[states.Length];
            for (var p = 0; p < states.Length; p++)
            {
                var state = states[p];
                var buffer = new Box3[state.Boxes.Count + 1];
                for (var i = 0; i < state.Boxes.Count; i++)
                {
                    buffer[i] = state.Boxes[i].Box;
                }

                Buffers[p] = buffer;
                BaseMetrics[p] = state.Boxes.Count == 0
                    ? null
                    : SurfaceQuality.EvaluatePallet(
                        state.Pallet,
                        buffer,
                        state.Boxes.Count,
                        SurfaceQuality.DefaultTopEpsilonMm,
                        SurfaceQuality.DefaultDeepDepressionMm);
            }
        }
    }

    private static int CompareCheapCandidates(
        in SurfaceCandidate a,
        in SurfaceCandidate b,
        in SurfaceRunOptions options)
    {
        var result = a.Box.Max.Z.CompareTo(b.Box.Max.Z);
        if (result != 0) return result;

        result = b.ContactArea.CompareTo(a.ContactArea);
        if (result != 0) return result;

        result = a.PalletIndex.CompareTo(b.PalletIndex);
        if (result != 0) return result;

        result = options.ReverseY ? b.Origin.Y.CompareTo(a.Origin.Y) : a.Origin.Y.CompareTo(b.Origin.Y);
        if (result != 0) return result;

        result = options.ReverseX ? b.Origin.X.CompareTo(a.Origin.X) : a.Origin.X.CompareTo(b.Origin.X);
        if (result != 0) return result;

        result = options.ReverseOrientation
            ? ((int)b.Orientation).CompareTo((int)a.Orientation)
            : ((int)a.Orientation).CompareTo((int)b.Orientation);
        if (result != 0) return result;

        return a.Sequence.CompareTo(b.Sequence);
    }

    private static int CompareExactQuality(
        in SurfaceCandidate candidate,
        in SurfaceQualityReport quality,
        in SurfaceCandidate otherCandidate,
        in SurfaceQualityReport otherQuality,
        in SurfaceRunOptions options)
    {
        int result;
        if (options.Objective is SurfaceObjective.LowestLayerDrop
            or SurfaceObjective.LowestLayerTop
            or SurfaceObjective.LowestLayerDensity)
        {
            result = candidate.Box.Min.Z.CompareTo(otherCandidate.Box.Min.Z);
            if (result != 0) return result;
        }

        switch (options.Objective)
        {
            case SurfaceObjective.FinalQuality:
                result = SurfaceAwareOptimizer.CompareQuality(quality, otherQuality);
                if (result != 0) return result;
                break;

            case SurfaceObjective.HeightTopFirst:
                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;

                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;

                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;
                break;

            case SurfaceObjective.HeightFirst:
                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;

                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;
                break;

            case SurfaceObjective.LowestLayerTop:
                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;

                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;
                break;

            case SurfaceObjective.LowestLayerDensity:
                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;

                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;

                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;
                break;

            case SurfaceObjective.TopDeviationFirst:
                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;

                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;
                break;

            case SurfaceObjective.DensityFirst:
                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;

                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;

                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;
                break;

            case SurfaceObjective.LowestLayerDrop:
            default:
                result = quality.MaxDropMm.CompareTo(otherQuality.MaxDropMm);
                if (result != 0) return result;

                result = quality.WorstTopDeviation.CompareTo(otherQuality.WorstTopDeviation);
                if (result != 0) return result;

                result = quality.WorstDeepDepressionRatio.CompareTo(otherQuality.WorstDeepDepressionRatio);
                if (result != 0) return result;

                // Prefer keeping a single pallet when flatness is equal: a partially filled
                // rectangle can look like a temporary lateral gap while the pallet is still
                // being built, and opening a fresh pallet would fragment the final layout.
                result = quality.UsedPalletCount.CompareTo(otherQuality.UsedPalletCount);
                if (result != 0) return result;

                result = quality.LateralGapRatio.CompareTo(otherQuality.LateralGapRatio);
                if (result != 0) return result;

                result = otherQuality.Fill.CompareTo(quality.Fill);
                if (result != 0) return result;

                result = quality.MaxTopHeightMm.CompareTo(otherQuality.MaxTopHeightMm);
                if (result != 0) return result;
                break;
        }

        return CompareCheapCandidates(candidate, otherCandidate, options);
    }

    private readonly record struct SurfaceCandidate(
        int PalletIndex,
        Orientation Orientation,
        Vec3 Origin,
        Box3 Box,
        long ContactArea,
        long Sequence);
}
