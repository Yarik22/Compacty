using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Picking;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Deterministic bounded local repair for a completed surface-aware layout: repeatedly tries to
/// relocate one topmost box to a better admissible position/orientation. All moves are checked by
/// the shared <see cref="PlacementEvaluator"/> and accepted only when the final quality strictly
/// improves. The work budget is a fixed number of candidate/exact evaluations (no wall clock),
/// so repeated runs are deterministic.
/// </summary>
internal sealed class SurfaceLocalSearch
{
    private const int MaxMoves = 12;
    private const int MaxMovablePerPass = 20;
    private const int MaxShortlist = 8;
    private const int MaxExactEvaluations = 400;
    private const int MaxCandidateChecks = 20_000;

    private readonly PalletizationProblem _problem;
    private readonly ICandidateGenerator _generator;
    private readonly IPlacementRule[] _customRules;
    private readonly RuleContext _context;
    private readonly Dictionary<PalletId, int> _palletIndex = new();
    private readonly Dictionary<ItemId, int> _chunkIndexByItemId;
    private readonly int _overhang;
    private readonly int _heightTolerance;
    private readonly Ratio _supportThreshold;
    private readonly bool _hasSupportThreshold;
    private readonly bool _trackEmptySpaces;
    private readonly List<Vec3> _origins = new();

    public SurfaceLocalSearch(
        PalletizationProblem problem,
        RuleSet rules,
        ICandidateGenerator generator)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(generator);

        _problem = problem;
        _generator = generator;
        _customRules = rules.PlacementRules
            .Where(rule => rule is not OrientationRule and not SupportRule)
            .ToArray();
        _context = new RuleContext(problem);
        for (var i = 0; i < problem.Pallets.Count; i++)
        {
            _palletIndex[problem.Pallets[i].Id] = i;
        }

        var chunkIndices = ChunkSplitter.GetItemChunkIndices(problem);
        _chunkIndexByItemId = new Dictionary<ItemId, int>(problem.Items.Count);
        for (var i = 0; i < problem.Items.Count; i++)
        {
            _chunkIndexByItemId[problem.Items[i].Id] = chunkIndices[i];
        }

        var settings = problem.Settings;
        _overhang = settings.Boundaries.OverhangToleranceMm;
        _heightTolerance = settings.Boundaries.HeightToleranceMm;
        _supportThreshold = settings.Support.EffectiveThreshold;
        _hasSupportThreshold = _supportThreshold.Numerator > 0;
        _trackEmptySpaces = generator is IEmptySpaceCandidateGenerator;
    }

    public PlacementSolution Improve(PlacementSolution solution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solution);
        cancellationToken.ThrowIfCancellationRequested();

        var entries = new List<Entry>[_problem.Pallets.Count];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = new List<Entry>();
        }

        foreach (var placement in solution.Placements)
        {
            if (!_palletIndex.TryGetValue(placement.PalletId, out var index))
            {
                continue;
            }

            var size = _problem.Catalog.GetSize(placement.ItemId);
            var box = OrientationGeometry.Place(size, placement.Orientation, placement.Origin);
            entries[index].Add(new Entry(placement, box));
        }

        var currentQuality = Evaluate(entries);
        var exactEvaluations = 0;
        var candidateChecks = 0;
        long sequence = 0;
        var moves = 0;

        while (moves < MaxMoves &&
               exactEvaluations < MaxExactEvaluations &&
               candidateChecks < MaxCandidateChecks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var movable = CollectTopmost(entries, sequence++);
            if (movable.Count == 0)
            {
                break;
            }

            var improved = false;
            var inspected = 0;
            foreach (var (palletIndex, entryIndex) in movable)
            {
                if (inspected++ >= MaxMovablePerPass ||
                    exactEvaluations >= MaxExactEvaluations ||
                    candidateChecks >= MaxCandidateChecks)
                {
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();
                var entry = entries[palletIndex][entryIndex];
                var autoOrientations = AutoOrientationPolicy.GetAllowedOrientations(
                    _problem.Catalog,
                    entry.Placement.ItemId);
                var orientedSizes = OrientationGeometry.DistinctAllowed(
                    _problem.Catalog.GetSize(entry.Placement.ItemId),
                    autoOrientations);
                if (orientedSizes.Count == 0)
                {
                    continue;
                }

                var states = BuildStates(entries, palletIndex, entryIndex);
                var placements = BuildPlacementList(entries, palletIndex, entryIndex);
                var view = new SearchLayoutView(placements, states);
                var candidates = new List<Candidate>();
                long cheapSequence = 0;

                for (var targetPallet = 0; targetPallet < states.Length; targetPallet++)
                {
                    var state = states[targetPallet];
                    foreach (var (orientation, orientedSize) in orientedSizes)
                    {
                        var baseArea = (long)orientedSize.Width * orientedSize.Depth;
                        CandidateOrigins.Generate(
                            _generator,
                            _generator is IBoxAwareCandidateGenerator,
                            state,
                            orientedSize,
                            _overhang,
                            state.ZLevels,
                            _origins);

                        foreach (var origin in _origins)
                        {
                            if (candidateChecks++ >= MaxCandidateChecks)
                            {
                                break;
                            }

                            var check = PlacementEvaluator.Evaluate(
                                state,
                                entry.Placement.ItemId,
                                orientation,
                                origin,
                                orientedSize,
                                baseArea,
                                _overhang,
                                _heightTolerance,
                                _supportThreshold,
                                _hasSupportThreshold,
                                _customRules,
                                view,
                                _context);
                            if (!check.IsAdmissible)
                            {
                                continue;
                            }

                            candidates.Add(new Candidate(
                                targetPallet,
                                orientation,
                                origin,
                                check.Box,
                                SearchHeuristics.ComputeContactArea(check.Box, state),
                                cheapSequence++));
                        }
                    }
                }

                if (candidates.Count == 0)
                {
                    continue;
                }

                candidates.Sort(CompareCandidates);
                Candidate? bestCandidate = null;
                SurfaceQualityReport? bestQuality = null;
                var evaluated = 0;
                for (var i = 0;
                     i < candidates.Count && evaluated < MaxShortlist && exactEvaluations < MaxExactEvaluations;
                     i++)
                {
                    var candidate = candidates[i];
                    if (!PreservesChunkOrder(
                            entry.Placement.ItemId,
                            candidate.Box,
                            entries,
                            palletIndex,
                            entryIndex,
                            candidate.PalletIndex))
                    {
                        continue;
                    }

                    evaluated++;
                    var quality = EvaluateAfterMove(
                        entries,
                        palletIndex,
                        entryIndex,
                        candidate.PalletIndex,
                        candidate.Box);
                    exactEvaluations++;
                    if (SurfaceAwareOptimizer.CompareQuality(quality, currentQuality) < 0 &&
                        (bestQuality is null ||
                         SurfaceAwareOptimizer.CompareQuality(quality, bestQuality) < 0))
                    {
                        bestCandidate = candidate;
                        bestQuality = quality;
                    }
                }

                if (bestCandidate is null)
                {
                    continue;
                }

                var selected = bestCandidate.Value;
                entries[palletIndex].RemoveAt(entryIndex);
                var targetPalletId = _problem.Pallets[selected.PalletIndex].Id;
                entries[selected.PalletIndex].Add(new Entry(
                    new Placement(
                        entry.Placement.ItemId,
                        targetPalletId,
                        selected.Orientation,
                        selected.Origin),
                    selected.Box));
                currentQuality = bestQuality!;
                moves++;
                improved = true;
                break;
            }

            if (!improved)
            {
                break;
            }
        }

        var finalPlacements = new List<Placement>(solution.Placements.Count);
        foreach (var palletEntries in entries)
        {
            foreach (var entry in palletEntries)
            {
                finalPlacements.Add(entry.Placement);
            }
        }

        return new PlacementSolution(
            finalPlacements,
            solution.Unplaced,
            new OptimizationDiagnostics(
                solution.Diagnostics.CandidatesEvaluated + candidateChecks,
                finalPlacements.Count,
                solution.Diagnostics.ItemsProcessed));
    }

    private bool PreservesChunkOrder(
        ItemId itemId,
        Box3 movedBox,
        List<Entry>[] entries,
        int sourcePallet,
        int sourceEntry,
        int targetPallet)
    {
        if (!_chunkIndexByItemId.TryGetValue(itemId, out var itemChunk))
        {
            return true;
        }

        var list = entries[targetPallet];
        for (var i = 0; i < list.Count; i++)
        {
            if (targetPallet == sourcePallet && i == sourceEntry)
            {
                continue;
            }

            var other = list[i].Box;
            if (other.MaxX <= movedBox.MinX || movedBox.MaxX <= other.MinX ||
                other.MaxY <= movedBox.MinY || movedBox.MaxY <= other.MinY)
            {
                continue;
            }

            if (!_chunkIndexByItemId.TryGetValue(list[i].Placement.ItemId, out var otherChunk))
            {
                continue;
            }

            // The moved box rests on an existing box from a later chunk.
            if (other.MaxZ == movedBox.MinZ && otherChunk > itemChunk)
            {
                return false;
            }

            // An existing box from an earlier chunk would rest on the moved later-chunk box.
            if (movedBox.MaxZ == other.MinZ && otherChunk < itemChunk)
            {
                return false;
            }
        }

        return true;
    }

    private List<(int PalletIndex, int EntryIndex)> CollectTopmost(
        List<Entry>[] entries,
        long sequence)
    {
        var movable = new List<(int PalletIndex, int EntryIndex, int Height, long Sequence)>();
        long order = sequence;
        for (var palletIndex = 0; palletIndex < entries.Length; palletIndex++)
        {
            var list = entries[palletIndex];
            for (var entryIndex = 0; entryIndex < list.Count; entryIndex++)
            {
                var box = list[entryIndex].Box;
                var hasAbove = false;
                foreach (var other in list)
                {
                    var candidate = other.Box;
                    if (candidate.Min.Z == box.Max.Z &&
                        candidate.Min.X < box.Max.X && box.Min.X < candidate.Max.X &&
                        candidate.Min.Y < box.Max.Y && box.Min.Y < candidate.Max.Y)
                    {
                        hasAbove = true;
                        break;
                    }
                }

                if (!hasAbove)
                {
                    movable.Add((palletIndex, entryIndex, box.MaxZ, order++));
                }
            }
        }

        movable.Sort(static (a, b) =>
        {
            var result = b.Height.CompareTo(a.Height);
            if (result != 0) return result;
            result = a.PalletIndex.CompareTo(b.PalletIndex);
            if (result != 0) return result;
            return a.Sequence.CompareTo(b.Sequence);
        });

        var result = new List<(int PalletIndex, int EntryIndex)>(movable.Count);
        foreach (var item in movable)
        {
            result.Add((item.PalletIndex, item.EntryIndex));
        }

        return result;
    }

    private PalletSearchState[] BuildStates(
        List<Entry>[] entries,
        int skipPallet,
        int skipEntry)
    {
        var states = new PalletSearchState[_problem.Pallets.Count];
        for (var i = 0; i < states.Length; i++)
        {
            states[i] = new PalletSearchState(
                _problem.Pallets[i],
                _overhang,
                _heightTolerance,
                _trackEmptySpaces);
        }

        for (var palletIndex = 0; palletIndex < entries.Length; palletIndex++)
        {
            var list = entries[palletIndex];
            for (var i = 0; i < list.Count; i++)
            {
                if (palletIndex == skipPallet && i == skipEntry)
                {
                    continue;
                }

                var entry = list[i];
                states[palletIndex].Add(new PlacedBox(entry.Placement.ItemId, entry.Box));
            }
        }

        return states;
    }

    private List<Placement> BuildPlacementList(
        List<Entry>[] entries,
        int skipPallet,
        int skipEntry)
    {
        var result = new List<Placement>();
        for (var palletIndex = 0; palletIndex < entries.Length; palletIndex++)
        {
            var list = entries[palletIndex];
            for (var i = 0; i < list.Count; i++)
            {
                if (palletIndex == skipPallet && i == skipEntry)
                {
                    continue;
                }

                result.Add(list[i].Placement);
            }
        }

        return result;
    }

    private SurfaceQualityReport Evaluate(List<Entry>[] entries)
    {
        var boxes = new Box3[entries.Length][];
        for (var i = 0; i < entries.Length; i++)
        {
            boxes[i] = entries[i].Select(e => e.Box).ToArray();
        }

        return SurfaceQuality.Evaluate(
            _problem.Pallets,
            boxes,
            SurfaceQuality.DefaultTopEpsilonMm,
            SurfaceQuality.DefaultDeepDepressionMm);
    }

    private SurfaceQualityReport EvaluateAfterMove(
        List<Entry>[] entries,
        int sourcePallet,
        int sourceEntry,
        int targetPallet,
        Box3 movedBox)
    {
        var boxes = new Box3[entries.Length][];
        for (var palletIndex = 0; palletIndex < entries.Length; palletIndex++)
        {
            var list = entries[palletIndex];
            var skip = palletIndex == sourcePallet;
            var add = palletIndex == targetPallet;
            var count = list.Count - (skip ? 1 : 0) + (add ? 1 : 0);
            var palletBoxes = new Box3[count];
            var offset = 0;
            for (var i = 0; i < list.Count; i++)
            {
                if (skip && i == sourceEntry)
                {
                    continue;
                }

                palletBoxes[offset++] = list[i].Box;
            }

            if (add)
            {
                palletBoxes[offset] = movedBox;
            }

            boxes[palletIndex] = palletBoxes;
        }

        return SurfaceQuality.Evaluate(
            _problem.Pallets,
            boxes,
            SurfaceQuality.DefaultTopEpsilonMm,
            SurfaceQuality.DefaultDeepDepressionMm);
    }

    private static int CompareCandidates(Candidate a, Candidate b)
    {
        var result = a.Box.Max.Z.CompareTo(b.Box.Max.Z);
        if (result != 0) return result;
        result = b.ContactArea.CompareTo(a.ContactArea);
        if (result != 0) return result;
        result = a.PalletIndex.CompareTo(b.PalletIndex);
        if (result != 0) return result;
        result = a.Origin.Y.CompareTo(b.Origin.Y);
        if (result != 0) return result;
        result = a.Origin.X.CompareTo(b.Origin.X);
        if (result != 0) return result;
        result = ((int)a.Orientation).CompareTo((int)b.Orientation);
        if (result != 0) return result;
        return a.Sequence.CompareTo(b.Sequence);
    }

    private readonly record struct Entry(Placement Placement, Box3 Box);

    private readonly record struct Candidate(
        int PalletIndex,
        Orientation Orientation,
        Vec3 Origin,
        Box3 Box,
        long ContactArea,
        long Sequence);
}
