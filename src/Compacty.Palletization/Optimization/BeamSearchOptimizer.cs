using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Deterministic beam search over the fixed item sequence. Every branch considers all pallets,
/// allowed distinct orientations and the candidate origins from <see cref="ICandidateGenerator"/>,
/// filters them by the same admissibility checks as Greedy, expands the best <see cref="BeamWidth"/>
/// candidates by the local heuristic, and keeps the best <see cref="BeamWidth"/> resulting
/// branches by placed count, imbalance, worst free space, height and deterministic order.
/// A beam width of 1 reproduces <see cref="GreedyExtremePointsOptimizer"/> exactly.
/// For widths greater than one the search runs a small deterministic portfolio of heuristic profiles,
/// candidate orderings and box-aware candidate origins (when the generator supports them), and returns
/// the best resulting branch by placed count, layout quality (no deep depressions or lateral gaps,
/// dense fill, balance) and the branch ranking as a deterministic tie-break.
/// </summary>
public sealed class BeamSearchOptimizer : IPlacementOptimizer
{
    public const string OptimizerId = "beam-search";
    public const int DefaultBeamWidth = 4;

    private readonly int _beamWidth;
    private readonly ICandidateGenerator _candidateGenerator;

    public string Id => OptimizerId;
    public int BeamWidth => _beamWidth;
    public ICandidateGenerator CandidateGenerator => _candidateGenerator;

    public BeamSearchOptimizer(int beamWidth = DefaultBeamWidth, ICandidateGenerator? candidateGenerator = null)
    {
        if (beamWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(beamWidth),
                beamWidth,
                "Beam width must be positive.");
        }

        _beamWidth = beamWidth;
        _candidateGenerator = candidateGenerator ?? new EmptyMaximalSpaceCandidateGenerator();
    }

    public PlacementSolution Optimize(
        PalletizationProblem problem,
        RuleSet rules,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);

        if (_beamWidth == 1)
        {
            var single = RunProfile(
                problem,
                rules,
                HeuristicProfile.ContactFirst,
                useBoxAnchors: true,
                ResidualSpacePreference.Smallest,
                CandidateOrdering.Default,
                cancellationToken);
            return ToSolution(single);
        }

        SearchBranch? bestBranch = null;
        foreach (var run in PortfolioRuns())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var branch = RunProfile(
                problem,
                rules,
                run.Profile,
                run.UseBoxAnchors,
                run.ResidualPreference,
                run.Ordering,
                cancellationToken);
            if (bestBranch is null ||
                ComparePortfolioQuality(branch, bestBranch, problem.Settings.Gates.TopEpsilonMm) < 0)
            {
                bestBranch = branch;
            }
        }

        return ToSolution(bestBranch!);
    }

    private PortfolioRun[] PortfolioRuns()
    {
        var defaultOrdering = CandidateOrdering.Default;
        var reverseX = new CandidateOrdering(HeightPreference.None, true, false, false);
        var flat = new CandidateOrdering(HeightPreference.MinHeight, false, false, false);
        var flatSquareRight = new CandidateOrdering(HeightPreference.HeightSquareDelta, true, false, false);

        if (_candidateGenerator is IEmptySpaceCandidateGenerator)
        {
            return new[]
            {
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Smallest, defaultOrdering),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.None, defaultOrdering),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Largest, defaultOrdering),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Smallest, reverseX),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Smallest, flat),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Smallest, flatSquareRight),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Largest, flatSquareRight),
            };
        }

        if (_candidateGenerator is IBoxAwareCandidateGenerator)
        {
            return new[]
            {
                new PortfolioRun(HeuristicProfile.ContactFirst, true, ResidualSpacePreference.Smallest, defaultOrdering),
                new PortfolioRun(HeuristicProfile.SupportFirst, true, ResidualSpacePreference.Smallest, defaultOrdering),
                new PortfolioRun(HeuristicProfile.SupportAboveHeight, true, ResidualSpacePreference.Smallest, defaultOrdering),
                new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Smallest, defaultOrdering),
            };
        }

        return new[]
        {
            new PortfolioRun(HeuristicProfile.ContactFirst, false, ResidualSpacePreference.Smallest, defaultOrdering),
            new PortfolioRun(HeuristicProfile.SupportFirst, false, ResidualSpacePreference.Smallest, defaultOrdering),
            new PortfolioRun(HeuristicProfile.SupportAboveHeight, false, ResidualSpacePreference.Smallest, defaultOrdering),
        };
    }

    private SearchBranch RunProfile(
        PalletizationProblem problem,
        RuleSet rules,
        HeuristicProfile profile,
        bool useBoxAnchors,
        ResidualSpacePreference residualPreference,
        CandidateOrdering ordering,
        CancellationToken cancellationToken)
    {
        var settings = problem.Settings;
        var pallets = problem.Pallets;
        var overhangTolerance = settings.Boundaries.OverhangToleranceMm;
        var heightTolerance = settings.Boundaries.HeightToleranceMm;
        var supportThreshold = settings.Support.EffectiveThreshold;
        var hasSupportThreshold = supportThreshold.Numerator > 0;

        // Built-in orientation and support constraints are enforced geometrically by PlacementEvaluator;
        // every other placement rule is evaluated through the rule contract.
        var customRules = rules.PlacementRules
            .Where(rule => rule is not OrientationRule and not SupportRule)
            .ToArray();

        var context = new RuleContext(problem);
        var catalog = problem.Catalog;
        var candidateOrigins = new List<Vec3>();
        var trackEmptySpaces = _candidateGenerator is IEmptySpaceCandidateGenerator;
        var beam = new List<SearchBranch>
        {
            SearchBranch.CreateEmpty(pallets, overhangTolerance, heightTolerance, trackEmptySpaces),
        };
        var greedyBranch = beam[0];
        long nextSequence = 1;

        for (var itemIndex = 0; itemIndex < problem.Items.Count; itemIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = problem.Items[itemIndex];
            var size = catalog.GetSize(item.Id);
            var allowedOrientations = catalog.GetAllowedOrientations(item.Id);
            var orientedSizes = OrientationGeometry.DistinctAllowed(size, allowedOrientations);
            var itemVolume = size.Volume;

            var next = new List<SearchBranch>();
            SearchBranch? nextGreedyBranch = null;
            foreach (var branch in beam)
            {
                cancellationToken.ThrowIfCancellationRequested();
                branch.ItemsProcessed++;
                var isGreedyParent = ReferenceEquals(branch, greedyBranch);

                if (orientedSizes.Count == 0)
                {
                    branch.Unplaced.Add(UnplacedItemFactory.NoAllowedOrientations(item));
                    next.Add(branch);
                    if (isGreedyParent)
                    {
                        nextGreedyBranch = branch;
                    }

                    continue;
                }

                var branchView = new SearchLayoutView(branch.Placements, branch.States);
                var bestCandidates = new List<PlacementCandidate>(_beamWidth);
                var rejections = new CandidateRejectionCounter();

                for (var palletIndex = 0; palletIndex < branch.States.Length; palletIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var state = branch.States[palletIndex];

                    foreach (var (orientation, orientedSize) in orientedSizes)
                    {
                        var baseArea = (long)orientedSize.Width * orientedSize.Depth;

                        CandidateOrigins.Generate(
                            _candidateGenerator,
                            useBoxAnchors,
                            state,
                            orientedSize,
                            overhangTolerance,
                            state.ZLevels,
                            candidateOrigins);

                        foreach (var point in candidateOrigins)
                        {
                            branch.CandidatesEvaluated++;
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
                                branchView,
                                context);

                            if (!rejections.Record(check.Rejection))
                            {
                                continue;
                            }

                            var candidate = new PlacementCandidate
                            {
                                PalletIndex = palletIndex,
                                Orientation = orientation,
                                Origin = point,
                                Box = check.Box,
                                SupportArea = check.SupportArea,
                                BaseArea = baseArea,
                                ContactArea = SearchHeuristics.ComputeContactArea(check.Box, state),
                                ResidualSpaceVolume = SearchHeuristics.ComputeResidualSpaceVolume(state, check.Box),
                                Imbalance = SearchHeuristics.ComputeImbalanceAfter(
                                    branch.States,
                                    palletIndex,
                                    itemVolume),
                            };

                            InsertBestCandidate(bestCandidates, candidate, _beamWidth, profile, residualPreference, ordering);
                        }
                    }
                }

                if (bestCandidates.Count == 0)
                {
                    branch.Unplaced.Add(rejections.ToUnplacedItem(item, size));
                    next.Add(branch);
                    if (isGreedyParent)
                    {
                        nextGreedyBranch = branch;
                    }

                    continue;
                }

                for (var candidateIndex = 0; candidateIndex < bestCandidates.Count; candidateIndex++)
                {
                    var candidate = bestCandidates[candidateIndex];
                    var child = branch.Clone(nextSequence++);
                    var state = child.States[candidate.PalletIndex];
                    var placement = new Placement(
                        item.Id,
                        state.Pallet.Id,
                        candidate.Orientation,
                        candidate.Origin);
                    child.Apply(
                        candidate.PalletIndex,
                        placement,
                        new PlacedBox(item.Id, candidate.Box));
                    next.Add(child);

                    if (isGreedyParent && candidateIndex == 0)
                    {
                        nextGreedyBranch = child;
                    }
                }
            }

            beam = SelectBest(next, _beamWidth, nextGreedyBranch);
            greedyBranch = nextGreedyBranch!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return SelectBest(beam, 1)[0];
    }

    private static PlacementSolution ToSolution(SearchBranch branch) =>
        new(
            branch.Placements,
            branch.Unplaced,
            new OptimizationDiagnostics(
                branch.CandidatesEvaluated,
                branch.CandidatesAccepted,
                branch.ItemsProcessed));

    private static void InsertBestCandidate(
        List<PlacementCandidate> best,
        in PlacementCandidate candidate,
        int capacity,
        HeuristicProfile profile,
        ResidualSpacePreference residualPreference,
        in CandidateOrdering ordering)
    {
        if (best.Count == capacity &&
            !SearchHeuristics.IsBetterGreedy(candidate, best[^1], profile, residualPreference, ordering))
        {
            return;
        }

        var index = 0;
        while (index < best.Count &&
               !SearchHeuristics.IsBetterGreedy(candidate, best[index], profile, residualPreference, ordering))
        {
            index++;
        }

        if (index >= capacity)
        {
            return;
        }

        best.Insert(index, candidate);
        if (best.Count > capacity)
        {
            best.RemoveAt(best.Count - 1);
        }
    }

    private static List<SearchBranch> SelectBest(
        List<SearchBranch> branches,
        int count,
        SearchBranch? protectedBranch = null)
    {
        var scored = new List<ScoredBranch>(branches.Count);
        foreach (var branch in branches)
        {
            scored.Add(new ScoredBranch(branch, Score(branch)));
        }

        scored.Sort(static (left, right) => CompareScores(left.Score, right.Score));

        var selectedCount = Math.Min(count, scored.Count);
        var selected = scored.GetRange(0, selectedCount);
        if (protectedBranch is not null &&
            !selected.Any(item => ReferenceEquals(item.Branch, protectedBranch)))
        {
            var protectedScore = Score(protectedBranch);
            if (selected.Count == count && selected.Count > 0)
            {
                selected[^1] = new ScoredBranch(protectedBranch, protectedScore);
            }
            else
            {
                selected.Add(new ScoredBranch(protectedBranch, protectedScore));
            }

            selected.Sort(static (left, right) => CompareScores(left.Score, right.Score));
        }

        var result = new List<SearchBranch>(selected.Count);
        foreach (var item in selected)
        {
            result.Add(item.Branch);
        }

        return result;
    }

    private static int ComparePortfolioQuality(SearchBranch left, SearchBranch right, int topEpsilonMm)
    {
        var placed = right.Placements.Count.CompareTo(left.Placements.Count);
        if (placed != 0)
        {
            return placed;
        }

        var usedPallets = CountUsedPallets(right).CompareTo(CountUsedPallets(left));
        if (usedPallets != 0)
        {
            return usedPallets;
        }

        var leftQuality = ComputePortfolioQuality(left, topEpsilonMm);
        var rightQuality = ComputePortfolioQuality(right, topEpsilonMm);
        if (Math.Abs(leftQuality - rightQuality) <= 1e-9)
        {
            // Equal quality keeps the earlier portfolio run, so deterministic ordering is preserved.
            return 0;
        }

        return leftQuality > rightQuality ? -1 : 1;
    }

    private static int CountUsedPallets(SearchBranch branch)
    {
        var count = 0;
        foreach (var state in branch.States)
        {
            if (state.Boxes.Count > 0)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Quality of a complete portfolio candidate used only to choose between finished layouts.
    /// Penalizes empty vertical gap columns, low volume fill and deep top depressions (depth as well
    /// as area), and rewards balanced occupancy between used pallets.
    /// </summary>
    private static double ComputePortfolioQuality(SearchBranch branch, int topEpsilonMm)
    {
        long totalBoundingVolume = 0;
        long totalGapVolume = 0;
        long totalRoofVolume = 0;
        long totalOccupiedVolume = 0;
        var worstTopDeviation = 0.0;
        var worstDropRatio = 0.0;
        var minShare = double.MaxValue;
        var maxShare = double.MinValue;
        var usedPalletCount = 0;

        // Include empty pallets in the balance: an otherwise dense layout must not silently
        // abandon a passed pallet or leave it much emptier than the others.
        foreach (var state in branch.States)
        {
            var share = (double)state.OccupiedVolume / state.Pallet.PalletVolume;
            if (share < minShare) minShare = share;
            if (share > maxShare) maxShare = share;
        }

        foreach (var state in branch.States)
        {
            if (state.Boxes.Count == 0)
            {
                continue;
            }

            usedPalletCount++;
            var field = HeightField.Build(state.Boxes.Select(b => b.Box));
            var topHeight = field.MaxHeight();
            if (topHeight <= 0)
            {
                continue;
            }

            long footprintArea = 0;
            long lowArea = 0;
            for (var ix = 0; ix < field.CellCountX; ix++)
            {
                var dx = field.XEdges[ix + 1] - field.XEdges[ix];
                for (var iy = 0; iy < field.CellCountY; iy++)
                {
                    var h = field.GetHeight(ix, iy);
                    if (h <= 0)
                    {
                        continue;
                    }

                    var dy = field.YEdges[iy + 1] - field.YEdges[iy];
                    var area = (long)dx * dy;
                    footprintArea += area;
                    if (topHeight - h > topEpsilonMm)
                    {
                        lowArea += area;
                    }
                }
            }

            if (footprintArea <= 0)
            {
                continue;
            }

            var deviation = (double)lowArea / footprintArea;
            if (deviation > worstTopDeviation)
            {
                worstTopDeviation = deviation;
            }

            var minCovered = field.MinCoveredHeight();
            if (minCovered > 0)
            {
                var dropRatio = (double)(topHeight - minCovered) / topHeight;
                if (dropRatio > worstDropRatio)
                {
                    worstDropRatio = dropRatio;
                }
            }

            var minX = int.MaxValue;
            var minY = int.MaxValue;
            var minZ = int.MaxValue;
            var maxX = int.MinValue;
            var maxY = int.MinValue;
            var maxZ = int.MinValue;
            foreach (var placed in state.Boxes)
            {
                var box = placed.Box;
                if (box.Min.X < minX) minX = box.Min.X;
                if (box.Min.Y < minY) minY = box.Min.Y;
                if (box.Min.Z < minZ) minZ = box.Min.Z;
                if (box.Max.X > maxX) maxX = box.Max.X;
                if (box.Max.Y > maxY) maxY = box.Max.Y;
                if (box.Max.Z > maxZ) maxZ = box.Max.Z;
            }

            var boundingVolume = (long)(maxX - minX) * (maxY - minY) * (maxZ - minZ);
            var roofVolume = footprintArea * topHeight;
            totalBoundingVolume += Math.Max(0L, boundingVolume);
            totalGapVolume += Math.Max(0L, boundingVolume - roofVolume);
            totalRoofVolume += roofVolume;
            totalOccupiedVolume += state.OccupiedVolume;
        }

        if (usedPalletCount == 0)
        {
            return 0;
        }

        var gapFree = totalBoundingVolume > 0
            ? 1.0 - Math.Clamp((double)totalGapVolume / totalBoundingVolume, 0.0, 1.0)
            : 1.0;
        var fill = totalRoofVolume > 0
            ? Math.Clamp((double)totalOccupiedVolume / totalRoofVolume, 0.0, 1.0)
            : 0.0;
        var areaFlatness = 1.0 - Math.Clamp(worstTopDeviation, 0.0, 1.0);
        // A depression is especially noticeable when its depth approaches half of the top height;
        // the factor reaches zero there instead of letting one tall spire dominate the layout.
        var depth = 1.0 - Math.Clamp(worstDropRatio * 2.0, 0.0, 1.0);
        var flatness = areaFlatness * depth;
        var balance = branch.States.Length > 1
            ? 1.0 - Math.Clamp(maxShare - minShare, 0.0, 1.0)
            : 1.0;

        var neatness = fill * 0.45 + flatness * 0.55;
        // Lateral gaps are a hard gate: a modest uncovered column strip must outweigh a small
        // gain in fill or flatness, so the gap-free share enters with a super-linear exponent.
        return Math.Pow(gapFree, 1.4) * Math.Clamp(neatness, 0.0, 1.0) * balance;
    }

    private static BranchScore Score(SearchBranch branch)
    {
        var imbalance = SearchHeuristics.ComputeCurrentImbalance(branch.States);
        var freeNumerator = 0L;
        var freeDenominator = 1L;
        var maxHeight = 0;

        foreach (var state in branch.States)
        {
            if (state.Boxes.Count == 0)
            {
                continue;
            }

            var minX = int.MaxValue;
            var minY = int.MaxValue;
            var minZ = int.MaxValue;
            var maxX = int.MinValue;
            var maxY = int.MinValue;
            var maxZ = int.MinValue;

            foreach (var placedBox in state.Boxes)
            {
                var box = placedBox.Box;
                if (box.Min.X < minX) minX = box.Min.X;
                if (box.Min.Y < minY) minY = box.Min.Y;
                if (box.Min.Z < minZ) minZ = box.Min.Z;
                if (box.Max.X > maxX) maxX = box.Max.X;
                if (box.Max.Y > maxY) maxY = box.Max.Y;
                if (box.Max.Z > maxZ) maxZ = box.Max.Z;
            }

            if (maxZ > maxHeight)
            {
                maxHeight = maxZ;
            }

            var boundingVolume = (long)(maxX - minX) * (maxY - minY) * (maxZ - minZ);
            if (boundingVolume > 0)
            {
                var free = Math.Max(0L, boundingVolume - state.OccupiedVolume);
                if ((Int128)free * freeDenominator > (Int128)freeNumerator * boundingVolume)
                {
                    freeNumerator = free;
                    freeDenominator = boundingVolume;
                }
            }
        }

        return new BranchScore(
            branch.Placements.Count,
            imbalance,
            freeNumerator,
            freeDenominator,
            maxHeight,
            branch.Sequence);
    }

    private static int CompareScores(in BranchScore left, in BranchScore right)
    {
        var result = right.PlacedCount.CompareTo(left.PlacedCount);
        if (result != 0) return result;

        result = SearchHeuristics.CompareImbalance(left.Imbalance, right.Imbalance);
        if (result != 0) return result;

        result = ((Int128)left.FreeNumerator * right.FreeDenominator)
            .CompareTo((Int128)right.FreeNumerator * left.FreeDenominator);
        if (result != 0) return result;

        result = left.MaxHeight.CompareTo(right.MaxHeight);
        if (result != 0) return result;

        return left.Sequence.CompareTo(right.Sequence);
    }

    private readonly record struct PortfolioRun(
        HeuristicProfile Profile,
        bool UseBoxAnchors,
        ResidualSpacePreference ResidualPreference,
        CandidateOrdering Ordering);

    private readonly record struct BranchScore(
        int PlacedCount,
        ImbalanceKey Imbalance,
        long FreeNumerator,
        long FreeDenominator,
        int MaxHeight,
        long Sequence);

    private readonly record struct ScoredBranch(SearchBranch Branch, BranchScore Score);
}
