using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Picking;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Column-based constructive planner. Compatible items of equal height are grouped into
/// rectangular "bricks" of a cell footprint (for example a 400x300 brick from one 400x300 item
/// or two rotated 300x200 items); the remaining items stay as single-item bricks. Selected bricks
/// are stacked into columns whose footprints tile a rectangular pallet area; column heights are
/// balanced with a deterministic randomized greedy plus local moves. Items that cannot be tiled
/// into columns are placed afterwards by a seeded surface-aware greedy completion.
/// </summary>
internal static class SurfaceColumnPlanner
{
    private const int Unit = 50;
    private const int QuickSeedCount = 2;
    private const int StartsPerPlan = 4;
    private const int PlansToRefine = 4;
    private const int ConstrainedPlansToRefine = 16;
    private const int MaxPlansPerMode = 1200;
    private const int MaxProfilesPerPallet = 200;
    private const int MaxTilingNodes = 150_000;
    private const int MaxColumnPlannerItems = 200;
    private const int MaxClassesInTiledSubset = 4;
    private const int MaxLeftoverForCompletion = 22;
    private const int MaxHeightExclusions = 3;
    private const int MaxCompletionCandidates = 32;

    // 90-degree rotated cell recipes produce the same canonical column classes and height
    // multisets, so each complementary pair only needs to be evaluated once.
    private static readonly (int Width, int Depth)[] CellModes =
    {
        (600, 400),
        (400, 300),
        (300, 200),
    };

    public static PlacementSolution? TryBuild(
        PalletizationProblem problem,
        RuleSet rules,
        ICandidateGenerator candidateGenerator,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(candidateGenerator);

        if (problem.Items.Count == 0 ||
            problem.Items.Count > MaxColumnPlannerItems ||
            problem.Pallets.Count == 0)
        {
            return null;
        }

        PlacementSolution? bestSolution = null;
        SurfaceQualityReport? bestQuality = null;
        var chunkIndices = ChunkSplitter.GetItemChunkIndices(problem);
        var stackRuleInfo = StackRuleInfo.From(rules);
        var seenModeSignatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (cellWidth, cellDepth) in CellModes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bricks = BuildBricks(
                problem,
                cellWidth,
                cellDepth,
                chunkIndices,
                stackRuleInfo,
                cancellationToken);
            if (bricks.Count == 0)
            {
                continue;
            }

            var classes = GroupClasses(bricks);
            if (classes.Count == 0)
            {
                continue;
            }

            var signature = BuildModeSignature(bricks, classes);
            if (!seenModeSignatures.Add(signature))
            {
                continue;
            }

            var tileable = classes
                .Where(c => c.Width % Unit == 0 && c.Depth % Unit == 0)
                .ToList();
            if (tileable.Count == 0)
            {
                continue;
            }

            if (tileable.Count == classes.Count && classes.Count <= MaxClassesInTiledSubset)
            {
                var full = TryBuildSubset(
                    problem,
                    rules,
                    candidateGenerator,
                    bricks,
                    classes,
                    classes,
                    excludedBrickIndices: null,
                    cancellationToken);
                ConsiderBest(ref bestSolution, ref bestQuality, full.Solution, full.Quality);
                if (bestQuality is not null && IsGoodEnough(bestQuality))
                {
                    return bestSolution;
                }

                if (full.Quality is not null && IsNearlyPerfect(full.Quality))
                {
                    continue;
                }
            }

            var dominant = tileable
                .OrderByDescending(c => c.BrickIndices.Count)
                .ThenBy(c => c.Index)
                .First();
            foreach (var cls in tileable)
            {
                if (cls.BrickIndices.Count < 2)
                {
                    continue;
                }

                var leftoverCount = CountLeftoverItems(bricks, classes, cls.Index, excluded: null);
                if (leftoverCount > MaxLeftoverForCompletion)
                {
                    continue;
                }

                cancellationToken.ThrowIfCancellationRequested();
                var subset = new List<BrickClass> { cls };
                var single = TryBuildSubset(
                    problem,
                    rules,
                    candidateGenerator,
                    bricks,
                    classes,
                    subset,
                    excludedBrickIndices: null,
                    cancellationToken);
                ConsiderBest(ref bestSolution, ref bestQuality, single.Solution, single.Quality);
                if (bestQuality is not null && IsGoodEnough(bestQuality))
                {
                    return bestSolution;
                }
            }

            // For a dominant column class, also try leaving part of one frequent brick height to
            // the greedy completion: the freed items can level low blocks or cap the other pallet.
            if (dominant.BrickIndices.Count >= 6)
            {
                var excludedHeights = dominant.BrickIndices
                    .Select(index => bricks[index].Height)
                    .GroupBy(height => height)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key)
                    .Take(MaxHeightExclusions)
                    .Select(group => group.Key)
                    .ToList();
                foreach (var height in excludedHeights)
                {
                    var heightBricks = dominant.BrickIndices
                        .Where(index => bricks[index].Height == height)
                        .ToList();
                    var excludeCounts = new List<int>();
                    for (var count = Math.Min(heightBricks.Count, 4); count >= 1; count--)
                    {
                        excludeCounts.Add(count);
                    }

                    foreach (var excludeCount in excludeCounts)
                    {
                        var excluded = new HashSet<int>(heightBricks.Take(excludeCount));
                        var leftoverCount = CountLeftoverItems(bricks, classes, dominant.Index, excluded);
                        if (leftoverCount == 0 || leftoverCount > MaxLeftoverForCompletion)
                        {
                            continue;
                        }

                        cancellationToken.ThrowIfCancellationRequested();
                        var subset = new List<BrickClass> { dominant };
                        var variant = TryBuildSubset(
                            problem,
                            rules,
                            candidateGenerator,
                            bricks,
                            classes,
                            subset,
                            excluded,
                            cancellationToken);
                        ConsiderBest(ref bestSolution, ref bestQuality, variant.Solution, variant.Quality);
                        if (bestQuality is not null && IsGoodEnough(bestQuality))
                        {
                            return bestSolution;
                        }
                    }
                }
            }
        }

        return bestSolution;
    }

    private static bool IsGoodEnough(SurfaceQualityReport quality) =>
        quality.MaxDropMm <= SurfaceQuality.DefaultDeepDepressionMm &&
        quality.WorstTopDeviation <= 0.10 &&
        quality.LateralGapRatio <= 0.045 &&
        quality.Fill >= 0.8;

    private static int CountLeftoverItems(
        List<ColumnBrick> bricks,
        List<BrickClass> classes,
        int selectedClassIndex,
        HashSet<int>? excluded)
    {
        var count = 0;
        foreach (var cls in classes)
        {
            foreach (var brickIndex in cls.BrickIndices)
            {
                var selected = cls.Index == selectedClassIndex &&
                    (excluded is null || !excluded.Contains(brickIndex));
                if (!selected)
                {
                    count += bricks[brickIndex].Boxes.Length;
                }
            }
        }

        return count;
    }

    private static string BuildModeSignature(List<ColumnBrick> bricks, List<BrickClass> classes)
    {
        var parts = new List<string>(bricks.Count);
        foreach (var cls in classes)
        {
            foreach (var brickIndex in cls.BrickIndices)
            {
                var brick = bricks[brickIndex];
                var itemIds = brick.Boxes.Select(b => b.ItemId.Value).OrderBy(id => id, StringComparer.Ordinal);
                parts.Add(
                    $"{cls.Width}x{cls.Depth}:{brick.Height}:{string.Join(',', itemIds)}");
            }
        }

        parts.Sort(StringComparer.Ordinal);
        return string.Join('|', parts);
    }

    private static bool IsNearlyPerfect(SurfaceQualityReport quality) =>
        quality.WorstTopDeviation <= 1e-9 &&
        quality.LateralGapRatio <= 1e-9 &&
        quality.Fill >= 0.8;

    private static void ConsiderBest(
        ref PlacementSolution? bestSolution,
        ref SurfaceQualityReport? bestQuality,
        PlacementSolution? candidate,
        SurfaceQualityReport? quality)
    {
        if (candidate is null || quality is null)
        {
            return;
        }

        if (bestQuality is null ||
            SurfaceAwareOptimizer.CompareQualityForSelection(quality, bestQuality) < 0)
        {
            bestSolution = candidate;
            bestQuality = quality;
        }
    }

    private static (PlacementSolution? Solution, SurfaceQualityReport? Quality) TryBuildSubset(
        PalletizationProblem problem,
        RuleSet rules,
        ICandidateGenerator candidateGenerator,
        List<ColumnBrick> allBricks,
        List<BrickClass> allClasses,
        List<BrickClass> subsetGlobalClasses,
        HashSet<int>? excludedBrickIndices,
        CancellationToken cancellationToken)
    {
        var subsetIds = new HashSet<int>(subsetGlobalClasses.Select(c => c.Index));
        var selectedFlags = new bool[allBricks.Count];
        var selectedOriginals = new List<ColumnBrick>();
        for (var i = 0; i < allBricks.Count; i++)
        {
            var brick = allBricks[i];
            if (subsetIds.Contains(brick.ClassIndex) &&
                (excludedBrickIndices is null || !excludedBrickIndices.Contains(i)))
            {
                selectedOriginals.Add(brick);
                selectedFlags[i] = true;
            }
        }

        if (selectedOriginals.Count == 0)
        {
            return (null, null);
        }

        // Build local re-indexed bricks and classes, dropping subset classes that became empty.
        var usedGlobalClasses = selectedOriginals
            .Select(b => b.ClassIndex)
            .Distinct()
            .Select(index => allClasses[index])
            .OrderByDescending(c => (long)c.Width * c.Depth)
            .ThenByDescending(c => c.Width)
            .ThenByDescending(c => c.Depth)
            .ToList();
        var localClasses = new List<BrickClass>();
        var globalToLocal = new Dictionary<int, int>();
        foreach (var cls in usedGlobalClasses)
        {
            globalToLocal[cls.Index] = localClasses.Count;
            localClasses.Add(new BrickClass(localClasses.Count, cls.Width, cls.Depth));
        }

        var bricks = new List<ColumnBrick>(selectedOriginals.Count);
        var leftoverItems = new List<ItemId>();
        for (var i = 0; i < allBricks.Count; i++)
        {
            var brick = allBricks[i];
            if (selectedFlags[i])
            {
                if (!brick.CanRotate)
                {
                    return (null, null);
                }

                bricks.Add(brick with { ClassIndex = globalToLocal[brick.ClassIndex] });
            }
            else
            {
                foreach (var sub in brick.Boxes)
                {
                    leftoverItems.Add(sub.ItemId);
                }
            }
        }

        for (var i = 0; i < localClasses.Count; i++)
        {
            localClasses[i].BrickIndices.Clear();
        }

        for (var i = 0; i < bricks.Count; i++)
        {
            localClasses[bricks[i].ClassIndex].BrickIndices.Add(i);
        }

        var tiler = new PalletTiler(localClasses);
        var profilesByPallet = new List<PalletProfile>[problem.Pallets.Count];
        var profileCache = new Dictionary<(int Width, int Depth), List<PalletProfile>>();
        for (var p = 0; p < problem.Pallets.Count; p++)
        {
            var pallet = problem.Pallets[p];
            var key = (pallet.Width, pallet.Depth);
            if (!profileCache.TryGetValue(key, out var profiles))
            {
                profiles = BuildProfiles(
                    pallet.Width,
                    pallet.Depth,
                    localClasses,
                    tiler,
                    cancellationToken);
                profileCache[key] = profiles;
            }

            profilesByPallet[p] = profiles;
            if (profiles.Count == 0)
            {
                return (null, null);
            }
        }

        var plans = new List<PlanCandidate>();
        for (var used = 1; used <= problem.Pallets.Count; used++)
        {
            var selected = new PalletProfile[used];
            ChoosePlans(
                used,
                0,
                problem,
                profilesByPallet,
                localClasses,
                selected,
                new int[localClasses.Count],
                plans,
                cancellationToken);
            if (plans.Count >= MaxPlansPerMode)
            {
                break;
            }
        }

        if (plans.Count == 0)
        {
            return (null, null);
        }

        var ranked = new List<(PlanCandidate Plan, SurfaceQualityReport Quality)>(plans.Count);
        foreach (var plan in plans)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var quickQuality = QuickEvaluate(problem, plan, bricks, localClasses);
            if (quickQuality is not null)
            {
                ranked.Add((plan, quickQuality));
            }
        }

        if (ranked.Count == 0)
        {
            return (null, null);
        }

        ranked.Sort(static (a, b) =>
        {
            var result = SurfaceAwareOptimizer.CompareQuality(a.Quality, b.Quality);
            if (result != 0) return result;
            return ComparePlans(a.Plan, b.Plan);
        });

        PlacementSolution? bestSolution = null;
        SurfaceQualityReport? bestQuality = null;
        var refineIndices = new List<int>();
        var hasStackFlags = bricks.Any(brick => brick.BlocksAbove || brick.ConflictsWithPeers);
        var refineLimit = hasStackFlags ? ConstrainedPlansToRefine : PlansToRefine;
        var refineCount = Math.Min(refineLimit, ranked.Count);
        for (var i = 0; i < refineCount; i++)
        {
            refineIndices.Add(i);
        }

        // Also refine the largest-footprint plan for each pallet count so low-profile flat
        // layouts are not discarded by the cheap greedy screen.
        for (var used = 1; used <= problem.Pallets.Count; used++)
        {
            var bestForUsed = -1;
            for (var i = 0; i < ranked.Count; i++)
            {
                if (ranked[i].Plan.UsedPallets != used)
                {
                    continue;
                }

                if (bestForUsed < 0 ||
                    ranked[i].Plan.Slots.Length > ranked[bestForUsed].Plan.Slots.Length ||
                    (ranked[i].Plan.Slots.Length == ranked[bestForUsed].Plan.Slots.Length &&
                     SurfaceAwareOptimizer.CompareQuality(ranked[i].Quality, ranked[bestForUsed].Quality) < 0))
                {
                    bestForUsed = i;
                }
            }

            if (bestForUsed >= 0 && !refineIndices.Contains(bestForUsed))
            {
                refineIndices.Add(bestForUsed);
            }
        }

        foreach (var rankedIndex in refineIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var plan = ranked[rankedIndex].Plan;
            var assignment = SearchPartition(problem, plan, bricks, localClasses, cancellationToken);
            if (assignment is null)
            {
                continue;
            }

            var corePlacements = EmitCore(problem, plan, bricks, assignment, cancellationToken);
            if (corePlacements is null)
            {
                continue;
            }

            var completed = CompleteAndValidate(
                problem,
                rules,
                candidateGenerator,
                corePlacements,
                leftoverItems,
                plan.UsedPallets,
                cancellationToken);
            if (completed.Solution is null || completed.Quality is null)
            {
                continue;
            }

            if (bestQuality is null ||
                SurfaceAwareOptimizer.CompareQualityForSelection(completed.Quality, bestQuality) < 0)
            {
                bestSolution = completed.Solution;
                bestQuality = completed.Quality;
            }
        }

        return (bestSolution, bestQuality);
    }

    private static (PlacementSolution? Solution, SurfaceQualityReport? Quality) CompleteAndValidate(
        PalletizationProblem problem,
        RuleSet rules,
        ICandidateGenerator candidateGenerator,
        List<Placement> corePlacements,
        List<ItemId> leftoverItems,
        int corePalletCount,
        CancellationToken cancellationToken)
    {
        if (leftoverItems.Count == 0)
        {
            if (!ValidatePlacements(problem, rules, corePlacements, cancellationToken))
            {
                return (null, null);
            }

            var solution = new PlacementSolution(
                corePlacements,
                Array.Empty<UnplacedItem>(),
                new OptimizationDiagnostics(0, corePlacements.Count, corePlacements.Count));
            return (solution, SurfaceAwareOptimizer.EvaluateSolution(problem, solution));
        }

        var catalog = problem.Catalog;
        var chunkIndices = ChunkSplitter.GetItemChunkIndices(problem);
        var chunkByItemId = new Dictionary<ItemId, int>(problem.Items.Count);
        for (var i = 0; i < problem.Items.Count; i++)
        {
            chunkByItemId[problem.Items[i].Id] = chunkIndices[i];
        }

        var orders = new List<List<ItemId>>
        {
            leftoverItems
                .OrderByDescending(id => (long)catalog.GetSize(id).Width * catalog.GetSize(id).Depth)
                .ThenByDescending(id => catalog.GetSize(id).Height)
                .ThenBy(id => id.Value, StringComparer.Ordinal)
                .ToList(),
            leftoverItems
                .OrderBy(id => chunkByItemId[id])
                .ThenByDescending(id => (long)catalog.GetSize(id).Width * catalog.GetSize(id).Depth)
                .ThenByDescending(id => catalog.GetSize(id).Height)
                .ThenBy(id => id.Value, StringComparer.Ordinal)
                .ToList(),
        };
        orders.Add(leftoverItems
            .OrderByDescending(id => catalog.GetSize(id).Height)
            .ThenByDescending(id => (long)catalog.GetSize(id).Width * catalog.GetSize(id).Depth)
            .ThenBy(id => id.Value, StringComparer.Ordinal)
            .ToList());
        orders.Add(leftoverItems
            .OrderBy(id => chunkByItemId[id])
            .ThenByDescending(id => catalog.GetSize(id).Height)
            .ThenByDescending(id => (long)catalog.GetSize(id).Width * catalog.GetSize(id).Depth)
            .ThenBy(id => id.Value, StringComparer.Ordinal)
            .ToList());
        if (leftoverItems.Count <= 6)
        {
            orders.Add(leftoverItems
                .OrderBy(id => id.Value, StringComparer.Ordinal)
                .ToList());
            orders.Add(leftoverItems
                .OrderBy(id => chunkByItemId[id])
                .ThenBy(id => id.Value, StringComparer.Ordinal)
                .ToList());
        }

        PlacementSolution? bestSolution = null;
        SurfaceQualityReport? bestQuality = null;
        var seenOrders = new HashSet<string>(StringComparer.Ordinal);
        var restrictedPasses = corePalletCount > 0 && corePalletCount < problem.Pallets.Count
            ? new[] { corePalletCount, 0 }
            : new[] { 0 };
        foreach (var minPalletIndex in restrictedPasses)
        {
            for (var orderIndex = 0; orderIndex < orders.Count; orderIndex++)
            {
                var order = orders[orderIndex];
                cancellationToken.ThrowIfCancellationRequested();
                var orderKey = $"{minPalletIndex}:{string.Join('|', order.Select(id => id.Value))}";
                if (!seenOrders.Add(orderKey))
                {
                    continue;
                }

                // Constrained greedy pass: never rests on a later chunk.
                var constrained = TryGreedyCompletion(
                    problem,
                    rules,
                    candidateGenerator,
                    corePlacements,
                    order,
                    minPalletIndex,
                    enforceChunkOrder: true,
                    chunkIndices,
                    cancellationToken);
                ConsiderCompletion(ref bestSolution, ref bestQuality, constrained);

                // Legacy greedy order followed by a vertical-layer repair can recover flat
                // columns where the greedy path temporarily puts a later-chunk base under an
                // earlier-chunk layer (for example a 600x400 box under four 300x200 boxes).
                if (leftoverItems.Count <= 16 && orderIndex < 2)
                {
                    var repaired = TryGreedyCompletion(
                        problem,
                        rules,
                        candidateGenerator,
                        corePlacements,
                        order,
                        minPalletIndex,
                        enforceChunkOrder: false,
                        chunkIndices,
                        cancellationToken);
                    ConsiderCompletion(ref bestSolution, ref bestQuality, repaired);
                }
            }

            if (bestSolution is not null && minPalletIndex != 0)
            {
                break;
            }
        }

        return (bestSolution, bestQuality);
    }

    private static void ConsiderCompletion(
        ref PlacementSolution? bestSolution,
        ref SurfaceQualityReport? bestQuality,
        (PlacementSolution? Solution, SurfaceQualityReport? Quality) candidate)
    {
        if (candidate.Solution is null || candidate.Quality is null)
        {
            return;
        }

        if (bestQuality is null ||
            SurfaceAwareOptimizer.CompareQualityForSelection(candidate.Quality, bestQuality) < 0)
        {
            bestSolution = candidate.Solution;
            bestQuality = candidate.Quality;
        }
    }

    private static (PlacementSolution? Solution, SurfaceQualityReport? Quality) TryGreedyCompletion(
        PalletizationProblem problem,
        RuleSet rules,
        ICandidateGenerator candidateGenerator,
        IReadOnlyList<Placement> corePlacements,
        IReadOnlyList<ItemId> order,
        int minPalletIndex,
        bool enforceChunkOrder,
        int[] chunkIndices,
        CancellationToken cancellationToken)
    {
        var catalog = problem.Catalog;
        var options = new SurfaceRunOptions(
            SurfaceItemOrder.InputOrder,
            SurfaceObjective.FinalQuality,
            MaxExactCandidates: MaxCompletionCandidates,
            MinPalletIndex: minPalletIndex,
            EnforceChunkOrder: enforceChunkOrder);
        var builder = new SurfacePlacementBuilder(
            problem,
            rules,
            candidateGenerator,
            options,
            corePlacements);
        var candidatesEvaluated = 0;
        var allPlaced = true;
        foreach (var itemId in order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = catalog.GetItem(itemId);
            var size = catalog.GetSize(itemId);
            var allowed = AutoOrientationPolicy.GetAllowedOrientations(catalog, itemId);
            var orientedSizes = OrientationGeometry.DistinctAllowed(size, allowed);
            if (orientedSizes.Count == 0)
            {
                allPlaced = false;
                break;
            }

            var rejections = new CandidateRejectionCounter();
            if (!builder.TryPlace(
                    item,
                    orientedSizes,
                    ref rejections,
                    ref candidatesEvaluated,
                    out _))
            {
                allPlaced = false;
                break;
            }
        }

        if (!allPlaced)
        {
            return (null, null);
        }

        var placements = builder.Placements.ToList();
        if (!enforceChunkOrder)
        {
            var repaired = SurfaceChunkRepair.TryRepair(problem, placements, chunkIndices);
            if (repaired is null)
            {
                return (null, null);
            }

            placements = repaired;
        }

        if (placements.Count != problem.Items.Count ||
            !ValidatePlacements(problem, rules, placements, cancellationToken))
        {
            return (null, null);
        }

        var solution = new PlacementSolution(
            placements,
            Array.Empty<UnplacedItem>(),
            new OptimizationDiagnostics(candidatesEvaluated, placements.Count, placements.Count));
        return (solution, SurfaceAwareOptimizer.EvaluateSolution(problem, solution));
    }

    private static bool ValidatePlacements(
        PalletizationProblem problem,
        RuleSet rules,
        IReadOnlyList<Placement> placements,
        CancellationToken cancellationToken)
    {
        var overhang = problem.Settings.Boundaries.OverhangToleranceMm;
        var heightTolerance = problem.Settings.Boundaries.HeightToleranceMm;
        var supportThreshold = problem.Settings.Support.EffectiveThreshold;
        var hasSupportThreshold = supportThreshold.Numerator > 0;
        var customRules = rules.PlacementRules
            .Where(rule => rule is not OrientationRule and not SupportRule)
            .ToArray();
        var context = new RuleContext(problem);
        var states = new PalletSearchState[problem.Pallets.Count];
        var stateByPallet = new Dictionary<PalletId, PalletSearchState>();
        for (var p = 0; p < states.Length; p++)
        {
            states[p] = new PalletSearchState(problem.Pallets[p], overhang, heightTolerance, false);
            stateByPallet[problem.Pallets[p].Id] = states[p];
        }

        var placedSoFar = new List<Placement>(placements.Count);
        var view = new SearchLayoutView(placedSoFar, states);
        foreach (var placement in placements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!stateByPallet.TryGetValue(placement.PalletId, out var state))
            {
                return false;
            }

            var size = problem.Catalog.GetSize(placement.ItemId);
            var oriented = OrientationGeometry.Apply(placement.Orientation, size);
            var baseArea = (long)oriented.Width * oriented.Depth;
            var check = PlacementEvaluator.Evaluate(
                state,
                placement.ItemId,
                placement.Orientation,
                placement.Origin,
                oriented,
                baseArea,
                overhang,
                heightTolerance,
                supportThreshold,
                hasSupportThreshold,
                customRules,
                view,
                context);
            if (!check.IsAdmissible)
            {
                return false;
            }

            placedSoFar.Add(placement);
            state.Add(new PlacedBox(placement.ItemId, check.Box));
        }

        return true;
    }

    private static List<ColumnBrick> BuildBricks(
        PalletizationProblem problem,
        int cellWidth,
        int cellDepth,
        int[] chunkIndices,
        StackRuleInfo stackRuleInfo,
        CancellationToken cancellationToken)
    {
        var catalog = problem.Catalog;
        var used = new bool[problem.Items.Count];
        var bricks = new List<ColumnBrick>();
        var aborted = false;

        Orientation? FindOrientation(Item item, int width, int depth, out Size3 orientedSize)
        {
            var size = catalog.GetSize(item.Id);
            var allowed = AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id);
            var options = OrientationGeometry.DistinctAllowed(size, allowed);
            foreach (var (orientation, candidate) in options)
            {
                if (candidate.Width == width && candidate.Depth == depth)
                {
                    orientedSize = candidate;
                    return orientation;
                }
            }

            orientedSize = default;
            return null;
        }

        bool CanRotateBrick(IReadOnlyList<SubBox> subBoxes)
        {
            foreach (var sub in subBoxes)
            {
                var size = catalog.GetSize(sub.ItemId);
                var allowed = AutoOrientationPolicy.GetAllowedOrientations(catalog, sub.ItemId);
                var options = OrientationGeometry.DistinctAllowed(size, allowed);
                var original = options.FirstOrDefault(o => o.Orientation == sub.Orientation);
                if (original.Orientation != sub.Orientation)
                {
                    return false;
                }

                if (sub.Width == sub.Depth)
                {
                    continue;
                }

                var swapped = SwapOrientation(sub.Orientation);
                var hasRotated = false;
                foreach (var (orientation, candidate) in options)
                {
                    if (orientation == swapped &&
                        candidate.Width == sub.Depth &&
                        candidate.Depth == sub.Width &&
                        candidate.Height == original.Size.Height)
                    {
                        hasRotated = true;
                        break;
                    }
                }

                if (!hasRotated)
                {
                    return false;
                }
            }

            return true;
        }

        // Single-item bricks with the cell footprint.
        for (var i = 0; i < problem.Items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = problem.Items[i];
            var orientation = FindOrientation(item, cellWidth, cellDepth, out var size);
            if (orientation is null)
            {
                continue;
            }

            var subs = new[]
            {
                new SubBox(item.Id, orientation.Value, 0, 0, size.Width, size.Depth),
            };
            if (!CanRotateBrick(subs))
            {
                return new List<ColumnBrick>();
            }

            used[i] = true;
            var flags = stackRuleInfo.Evaluate(problem, subs);
            bricks.Add(new ColumnBrick(
                cellWidth,
                cellDepth,
                size.Height,
                subs,
                CanRotate: true,
                ChunkIndex: chunkIndices[i],
                BlocksAbove: flags.BlocksAbove,
                ConflictsWithPeers: flags.ConflictsWithPeers));
        }

        if (cellWidth % 2 == 0)
        {
            AddGroups(cellWidth / 2, cellDepth, 2, layout: 0);
        }

        if (cellDepth % 2 == 0)
        {
            AddGroups(cellWidth, cellDepth / 2, 2, layout: 1);
        }

        if (cellWidth % 2 == 0 && cellDepth % 2 == 0)
        {
            AddGroups(cellWidth / 2, cellDepth / 2, 4, layout: 2);
        }

        if (aborted)
        {
            return new List<ColumnBrick>();
        }

        // Remaining items become single-item bricks of their own footprint.
        for (var i = 0; i < problem.Items.Count; i++)
        {
            if (used[i])
            {
                continue;
            }

            var item = problem.Items[i];
            var size = catalog.GetSize(item.Id);
            var allowed = AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id);
            var options = OrientationGeometry.DistinctAllowed(size, allowed);
            if (options.Count == 0)
            {
                continue;
            }

            var (orientation, oriented) = options[0];
            var subs = new[]
            {
                new SubBox(item.Id, orientation, 0, 0, oriented.Width, oriented.Depth),
            };
            used[i] = true;
            var flags = stackRuleInfo.Evaluate(problem, subs);
            bricks.Add(new ColumnBrick(
                oriented.Width,
                oriented.Depth,
                oriented.Height,
                subs,
                CanRotateBrick(subs),
                ChunkIndex: chunkIndices[i],
                BlocksAbove: flags.BlocksAbove,
                ConflictsWithPeers: flags.ConflictsWithPeers));
        }

        return bricks;

        void AddGroups(int subWidth, int subDepth, int groupSize, int layout)
        {
            // Bricks must not mix chunks: chunks are assembled bottom-up, so every brick
            // (a single horizontal layer) belongs to exactly one chunk.
            var groups = new Dictionary<(int Chunk, int Height, Orientation Orientation), List<int>>();
            var order = new List<(int Chunk, int Height, Orientation Orientation)>();
            for (var i = 0; i < problem.Items.Count; i++)
            {
                if (used[i])
                {
                    continue;
                }

                var item = problem.Items[i];
                var orientation = FindOrientation(item, subWidth, subDepth, out var size);
                if (orientation is null)
                {
                    continue;
                }

                var key = (chunkIndices[i], size.Height, orientation.Value);
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    groups[key] = list;
                    order.Add(key);
                }

                list.Add(i);
            }

            order.Sort((a, b) =>
            {
                var result = a.Chunk.CompareTo(b.Chunk);
                if (result != 0) return result;
                result = b.Height.CompareTo(a.Height);
                if (result != 0) return result;
                return ((int)a.Orientation).CompareTo((int)b.Orientation);
            });

            foreach (var key in order)
            {
                var list = groups[key];
                var offset = 0;
                while (offset + groupSize <= list.Count)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var subs = new SubBox[groupSize];
                    for (var k = 0; k < groupSize; k++)
                    {
                        var index = list[offset + k];
                        var (x, y) = layout switch
                        {
                            0 => (k * subWidth, 0),
                            1 => (0, k * subDepth),
                            _ => ((k % 2) * subWidth, (k / 2) * subDepth),
                        };
                        subs[k] = new SubBox(
                            problem.Items[index].Id,
                            key.Orientation,
                            x,
                            y,
                            subWidth,
                            subDepth);
                    }

                    if (!CanRotateBrick(subs))
                    {
                        aborted = true;
                        break;
                    }

                    for (var k = 0; k < groupSize; k++)
                    {
                        used[list[offset + k]] = true;
                    }

                    var flags = stackRuleInfo.Evaluate(problem, subs);
                    bricks.Add(new ColumnBrick(
                        cellWidth,
                        cellDepth,
                        key.Height,
                        subs,
                        CanRotate: true,
                        ChunkIndex: key.Chunk,
                        BlocksAbove: flags.BlocksAbove,
                        ConflictsWithPeers: flags.ConflictsWithPeers));
                    offset += groupSize;
                }

                if (aborted)
                {
                    break;
                }
            }
        }
    }

    private static List<BrickClass> GroupClasses(List<ColumnBrick> bricks)
    {
        var byKey = new Dictionary<(int Width, int Depth), BrickClass>();
        var order = new List<(int Width, int Depth)>();
        for (var i = 0; i < bricks.Count; i++)
        {
            var brick = bricks[i];
            var key = (Math.Min(brick.Width, brick.Depth), Math.Max(brick.Width, brick.Depth));
            if (!byKey.TryGetValue(key, out var cls))
            {
                cls = new BrickClass(byKey.Count, key.Item1, key.Item2);
                byKey[key] = cls;
                order.Add(key);
            }

            cls.BrickIndices.Add(i);
        }

        order.Sort((a, b) =>
        {
            var result = ((long)b.Width * b.Depth).CompareTo((long)a.Width * a.Depth);
            if (result != 0) return result;
            result = b.Width.CompareTo(a.Width);
            if (result != 0) return result;
            return b.Depth.CompareTo(a.Depth);
        });

        var result = new List<BrickClass>(order.Count);
        for (var index = 0; index < order.Count; index++)
        {
            var cls = byKey[order[index]];
            cls.Index = index;
            result.Add(cls);
            foreach (var brickIndex in cls.BrickIndices)
            {
                bricks[brickIndex] = bricks[brickIndex] with { ClassIndex = index };
            }
        }

        return result;
    }

    private static List<PalletProfile> BuildProfiles(
        int palletWidth,
        int palletDepth,
        List<BrickClass> classes,
        PalletTiler tiler,
        CancellationToken cancellationToken)
    {
        var profiles = new List<PalletProfile>();
        var counts = new int[classes.Count];
        var maxCounts = new int[classes.Count];
        for (var c = 0; c < classes.Count; c++)
        {
            var cls = classes[c];
            var maxByArea = (palletWidth * palletDepth) / (cls.Width * cls.Depth);
            maxCounts[c] = Math.Min(cls.BrickIndices.Count, maxByArea);
        }

        Enumerate(0, 0);
        return profiles;

        void Enumerate(int classIndex, int slots)
        {
            if (classIndex == classes.Count)
            {
                if (slots == 0)
                {
                    return;
                }

                if (tiler.TryTile(palletWidth, palletDepth, counts, out var slotSpecs))
                {
                    profiles.Add(new PalletProfile(profiles.Count, (int[])counts.Clone(), slotSpecs));
                }

                return;
            }

            var limit = maxCounts[classIndex];
            for (var count = 0; count <= limit; count++)
            {
                if (profiles.Count >= MaxProfilesPerPallet)
                {
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();
                counts[classIndex] = count;
                Enumerate(classIndex + 1, slots + count);
            }

            counts[classIndex] = 0;
        }
    }

    private static void ChoosePlans(
        int usedPallets,
        int palletIndex,
        PalletizationProblem problem,
        List<PalletProfile>[] profilesByPallet,
        List<BrickClass> classes,
        PalletProfile[] selected,
        int[] totals,
        List<PlanCandidate> plans,
        CancellationToken cancellationToken)
    {
        if (plans.Count >= MaxPlansPerMode)
        {
            return;
        }

        if (palletIndex == usedPallets)
        {
            for (var c = 0; c < classes.Count; c++)
            {
                if (totals[c] < 1 || totals[c] > classes[c].BrickIndices.Count)
                {
                    return;
                }
            }

            var slots = new List<SlotPlacement>();
            for (var p = 0; p < usedPallets; p++)
            {
                var profile = selected[p];
                foreach (var slot in profile.Slots)
                {
                    slots.Add(new SlotPlacement(
                        p,
                        slot.X,
                        slot.Y,
                        slot.Width,
                        slot.Depth,
                        slot.ClassIndex));
                }
            }

            if (slots.Count == 0)
            {
                return;
            }

            var countsKey = new int[classes.Count];
            for (var p = 0; p < usedPallets; p++)
            {
                for (var c = 0; c < classes.Count; c++)
                {
                    countsKey[c] += selected[p].Counts[c];
                }
            }

            plans.Add(new PlanCandidate(
                slots.ToArray(),
                usedPallets,
                countsKey,
                selected.Select(p => p.Index).ToArray()));
            return;
        }

        var profiles = profilesByPallet[palletIndex];
        var startIndex = 0;
        if (palletIndex > 0 &&
            SamePalletSpec(problem.Pallets[palletIndex], problem.Pallets[palletIndex - 1]))
        {
            startIndex = selected[palletIndex - 1].Index;
        }

        for (var i = startIndex; i < profiles.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var profile = profiles[i];
            var feasible = true;
            for (var c = 0; c < classes.Count; c++)
            {
                if (totals[c] + profile.Counts[c] > classes[c].BrickIndices.Count)
                {
                    feasible = false;
                    break;
                }
            }

            if (!feasible)
            {
                continue;
            }

            selected[palletIndex] = profile;
            for (var c = 0; c < classes.Count; c++)
            {
                totals[c] += profile.Counts[c];
            }

            ChoosePlans(
                usedPallets,
                palletIndex + 1,
                problem,
                profilesByPallet,
                classes,
                selected,
                totals,
                plans,
                cancellationToken);

            for (var c = 0; c < classes.Count; c++)
            {
                totals[c] -= profile.Counts[c];
            }

            if (plans.Count >= MaxPlansPerMode)
            {
                break;
            }
        }
    }

    private static bool SamePalletSpec(PalletSpec a, PalletSpec b) =>
        a.Width == b.Width && a.Depth == b.Depth && a.MaxHeight == b.MaxHeight;

    /// <summary>
    /// Checks whether the bricks of a column can be ordered bottom-up without violating stacking
    /// tag rules while keeping chunks in non-decreasing order: a brick with
    /// <see cref="ColumnBrick.BlocksAbove"/> must be the column top and conflicting bricks must not
    /// touch. Within one chunk bricks may be reordered freely.
    /// </summary>
    private static bool IsColumnOrderable(IReadOnlyList<int> column, List<ColumnBrick> bricks) =>
        TryOrderColumn(column, bricks, out _, buildOrder: false);

    internal static bool TryOrderColumn(
        IReadOnlyList<int> column,
        List<ColumnBrick> bricks,
        out List<int> ordered,
        bool buildOrder = true)
    {
        ordered = new List<int>();
        if (column.Count == 0)
        {
            return true;
        }

        var hasFlags = false;
        for (var i = 0; i < column.Count; i++)
        {
            var brick = bricks[column[i]];
            if (brick.BlocksAbove || brick.ConflictsWithPeers)
            {
                hasFlags = true;
                break;
            }
        }

        if (!hasFlags)
        {
            if (buildOrder)
            {
                var list = new List<int>(column);
                list.Sort((a, b) =>
                {
                    var chunkOrder = bricks[a].ChunkIndex.CompareTo(bricks[b].ChunkIndex);
                    return chunkOrder != 0 ? chunkOrder : a.CompareTo(b);
                });
                ordered = list;
            }

            return true;
        }

        var chunkMap = new Dictionary<int, ColumnChunk>();
        foreach (var brickIndex in column)
        {
            var brick = bricks[brickIndex];
            if (!chunkMap.TryGetValue(brick.ChunkIndex, out var group))
            {
                group = new ColumnChunk(brick.ChunkIndex);
                chunkMap[brick.ChunkIndex] = group;
            }

            if (brick.BlocksAbove)
            {
                if (group.Blocked >= 0)
                {
                    return false;
                }

                group.Blocked = brickIndex;
            }
            else if (brick.ConflictsWithPeers)
            {
                group.Special.Add(brickIndex);
            }
            else
            {
                group.Neutral.Add(brickIndex);
            }
        }

        var chunks = chunkMap.Values.OrderBy(group => group.Chunk).ToList();
        var blockedChunk = -1;
        for (var i = 0; i < chunks.Count; i++)
        {
            chunks[i].Neutral.Sort();
            chunks[i].Special.Sort();
            if (chunks[i].Blocked >= 0)
            {
                if (blockedChunk >= 0)
                {
                    return false;
                }

                blockedChunk = i;
            }
        }

        if (blockedChunk >= 0 && blockedChunk != chunks.Count - 1)
        {
            return false;
        }

        // want: 0 = any final state, 1 = arrangement ends neutral, 2 = arrangement ends special.
        var feasibleMemo = new Dictionary<(int W, int N, bool Prev, int Want), bool>();
        bool Feasible(int w, int n, bool prevSpecial, int want)
        {
            var key = (w, n, prevSpecial, want);
            if (feasibleMemo.TryGetValue(key, out var cached))
            {
                return cached;
            }

            bool result;
            if (w == 0 && n == 0)
            {
                result = want == 0 || (want == 1 ? !prevSpecial : prevSpecial);
            }
            else
            {
                result = false;
                if (w > 0 && !prevSpecial && Feasible(w - 1, n, true, want))
                {
                    result = true;
                }
                else if (n > 0 && Feasible(w, n - 1, false, want))
                {
                    result = true;
                }
            }

            feasibleMemo[key] = result;
            return result;
        }

        var chunkWant = new int[chunks.Count];
        var solveMemo = new Dictionary<(int Position, bool PrevSpecial), bool>();
        bool SolveChunks(int position, bool prevSpecial)
        {
            if (position == chunks.Count)
            {
                return true;
            }

            var key = (position, prevSpecial);
            if (solveMemo.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var group = chunks[position];
            bool result;
            if (group.Blocked >= 0)
            {
                var want = bricks[group.Blocked].ConflictsWithPeers ? 1 : 0;
                result = Feasible(group.Special.Count, group.Neutral.Count, prevSpecial, want);
                if (result)
                {
                    chunkWant[position] = want;
                }
            }
            else if (Feasible(group.Special.Count, group.Neutral.Count, prevSpecial, 1) &&
                     SolveChunks(position + 1, false))
            {
                chunkWant[position] = 1;
                result = true;
            }
            else if (Feasible(group.Special.Count, group.Neutral.Count, prevSpecial, 2) &&
                     SolveChunks(position + 1, true))
            {
                chunkWant[position] = 2;
                result = true;
            }
            else
            {
                result = false;
            }

            solveMemo[key] = result;
            return result;
        }

        if (!SolveChunks(0, false))
        {
            return false;
        }

        if (!buildOrder)
        {
            return true;
        }

        var resultOrder = new List<int>(column.Count);
        var previousSpecial = false;
        for (var position = 0; position < chunks.Count; position++)
        {
            var group = chunks[position];
            var want = chunkWant[position];
            var w = group.Special.Count;
            var n = group.Neutral.Count;
            var specialIndex = 0;
            var neutralIndex = 0;
            var localPrevSpecial = previousSpecial;
            while (w > 0 || n > 0)
            {
                if (n > 0 && Feasible(w, n - 1, false, want))
                {
                    resultOrder.Add(group.Neutral[neutralIndex++]);
                    n--;
                    localPrevSpecial = false;
                }
                else if (w > 0 && !localPrevSpecial && Feasible(w - 1, n, true, want))
                {
                    resultOrder.Add(group.Special[specialIndex++]);
                    w--;
                    localPrevSpecial = true;
                }
                else
                {
                    return false;
                }
            }

            if (group.Blocked >= 0)
            {
                resultOrder.Add(group.Blocked);
                previousSpecial = bricks[group.Blocked].ConflictsWithPeers;
            }
            else
            {
                previousSpecial = want == 2;
            }
        }

        ordered = resultOrder;
        return true;
    }

    private static bool IsAssignmentOrderable(List<int>[] assignment, List<ColumnBrick> bricks)
    {
        for (var s = 0; s < assignment.Length; s++)
        {
            if (!IsColumnOrderable(assignment[s], bricks))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsColumnOrderableWith(
        IReadOnlyList<int> column,
        int brickIndex,
        List<ColumnBrick> bricks)
    {
        var added = bricks[brickIndex];
        if (!added.BlocksAbove && !added.ConflictsWithPeers)
        {
            return true;
        }

        var temp = new List<int>(column.Count + 1);
        temp.AddRange(column);
        temp.Add(brickIndex);
        return IsColumnOrderable(temp, bricks);
    }

    private static bool IsColumnOrderableWithout(
        IReadOnlyList<int> column,
        int position,
        List<ColumnBrick> bricks)
    {
        var temp = new List<int>(column.Count - 1);
        for (var i = 0; i < column.Count; i++)
        {
            if (i != position)
            {
                temp.Add(column[i]);
            }
        }

        return IsColumnOrderable(temp, bricks);
    }

    private static bool IsColumnOrderableReplaced(
        IReadOnlyList<int> column,
        int position,
        int replacement,
        List<ColumnBrick> bricks)
    {
        var temp = new List<int>(column.Count);
        for (var i = 0; i < column.Count; i++)
        {
            temp.Add(i == position ? replacement : column[i]);
        }

        return IsColumnOrderable(temp, bricks);
    }

    private sealed class ColumnChunk
    {
        public ColumnChunk(int chunk)
        {
            Chunk = chunk;
        }

        public int Chunk { get; }
        public List<int> Neutral { get; } = new();
        public List<int> Special { get; } = new();
        public int Blocked { get; set; } = -1;
    }

    private static SurfaceQualityReport? QuickEvaluate(
        PalletizationProblem problem,
        PlanCandidate plan,
        List<ColumnBrick> bricks,
        List<BrickClass> classes)
    {
        SurfaceQualityReport? best = null;
        for (var seed = 0; seed < QuickSeedCount; seed++)
        {
            var assignment = GreedyAssign(plan, bricks, classes, 104_729 * (seed + 1) + plan.Slots.Length);
            if (assignment is null || !IsAssignmentOrderable(assignment, bricks))
            {
                continue;
            }

            var quality = EvaluateHeights(problem, plan, ComputeHeights(assignment, bricks, plan.Slots.Length));
            if (quality is null)
            {
                continue;
            }

            if (best is null ||
                SurfaceAwareOptimizer.CompareQuality(quality, best) < 0)
            {
                best = quality;
            }
        }

        return best;
    }

    private static int[] ComputeHeights(List<int>[] assignment, List<ColumnBrick> bricks, int slotCount)
    {
        var heights = new int[slotCount];
        for (var s = 0; s < slotCount; s++)
        {
            var height = 0;
            foreach (var brickIndex in assignment[s])
            {
                height += bricks[brickIndex].Height;
            }

            heights[s] = height;
        }

        return heights;
    }

    private static List<int>[]? GreedyAssign(
        PlanCandidate plan,
        List<ColumnBrick> bricks,
        List<BrickClass> classes,
        int seed)
    {
        var rng = new Random(seed);
        var slotsByClass = SlotsByClass(plan, classes);
        var assignment = new List<int>[plan.Slots.Length];
        for (var i = 0; i < assignment.Length; i++)
        {
            assignment[i] = new List<int>();
        }

        var heights = new int[plan.Slots.Length];
        var hasStackFlags = bricks.Any(brick => brick.BlocksAbove || brick.ConflictsWithPeers);
        var order = Enumerable.Range(0, bricks.Count)
            .OrderByDescending(i => bricks[i].Height)
            .ThenBy(i => !hasStackFlags
                ? 0
                : bricks[i].BlocksAbove
                    ? 2
                    : bricks[i].ConflictsWithPeers
                        ? 1
                        : 0)
            .ThenBy(i => i)
            .ToArray();
        foreach (var brickIndex in order)
        {
            var brick = bricks[brickIndex];
            var candidates = slotsByClass[brick.ClassIndex];
            var minHeight = int.MaxValue;
            for (var i = 0; i < candidates.Length; i++)
            {
                var slotIndex = candidates[i];
                if (!IsColumnOrderableWith(assignment[slotIndex], brickIndex, bricks))
                {
                    continue;
                }

                var h = heights[slotIndex];
                if (h < minHeight) minHeight = h;
            }

            if (minHeight == int.MaxValue)
            {
                return null;
            }

            var pickCount = 0;
            var picked = -1;
            for (var i = 0; i < candidates.Length; i++)
            {
                var slotIndex = candidates[i];
                if (heights[slotIndex] != minHeight ||
                    !IsColumnOrderableWith(assignment[slotIndex], brickIndex, bricks))
                {
                    continue;
                }

                pickCount++;
                if (rng.Next(pickCount) == 0)
                {
                    picked = slotIndex;
                }
            }

            assignment[picked].Add(brickIndex);
            heights[picked] += brick.Height;
        }

        return assignment;
    }

    private const int PartitionIterations = 3_000;

    private static List<int>[]? SearchPartition(
        PalletizationProblem problem,
        PlanCandidate plan,
        List<ColumnBrick> bricks,
        List<BrickClass> classes,
        CancellationToken cancellationToken)
    {
        var slotsByClass = SlotsByClass(plan, classes);
        var movableClasses = Enumerable.Range(0, classes.Count)
            .Where(c => slotsByClass[c].Length > 1)
            .ToArray();
        List<int>[]? best = null;
        SurfaceQualityReport? bestQuality = null;
        var slotCount = plan.Slots.Length;

        for (var start = 0; start < StartsPerPlan; start++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var assignment = GreedyAssign(plan, bricks, classes, 7919 * (start + 1) + slotCount * 37 + bricks.Count);
            if (assignment is null || !IsAssignmentOrderable(assignment, bricks))
            {
                continue;
            }

            var heights = ComputeHeights(assignment, bricks, slotCount);
            var currentQuality = EvaluateHeights(problem, plan, heights);
            if (currentQuality is null)
            {
                continue;
            }

            var currentSpread = HeightSpread(plan, heights);
            var rng = new Random(104_729 * (start + 1) + slotCount * 97 + bricks.Count * 13);
            for (var iteration = 0;
                 iteration < PartitionIterations && movableClasses.Length > 0;
                 iteration++)
            {
                if ((iteration & 255) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var classIndex = movableClasses[rng.Next(movableClasses.Length)];
                var classSlots = slotsByClass[classIndex];
                var aPosition = rng.Next(classSlots.Length);
                var bPosition = rng.Next(classSlots.Length - 1);
                if (bPosition >= aPosition)
                {
                    bPosition++;
                }

                var a = classSlots[aPosition];
                var b = classSlots[bPosition];
                if (rng.Next(3) == 0)
                {
                    // Move one brick to another slot of the same class.
                    if (assignment[a].Count <= 1)
                    {
                        continue;
                    }

                    var brickPosition = rng.Next(assignment[a].Count);
                    var brickIndex = assignment[a][brickPosition];
                    var brickHeight = bricks[brickIndex].Height;
                    var limitB = problem.Pallets[plan.Slots[b].PalletIndex].MaxHeight;
                    if (heights[b] + brickHeight > limitB)
                    {
                        continue;
                    }

                    if (!IsColumnOrderableWithout(assignment[a], brickPosition, bricks) ||
                        !IsColumnOrderableWith(assignment[b], brickIndex, bricks))
                    {
                        continue;
                    }

                    assignment[a].RemoveAt(brickPosition);
                    assignment[b].Add(brickIndex);
                    heights[a] -= brickHeight;
                    heights[b] += brickHeight;
                    var candidateSpread = HeightSpread(plan, heights);
                    if (candidateSpread < currentSpread - 1e-6)
                    {
                        currentSpread = candidateSpread;
                        currentQuality = EvaluateHeights(problem, plan, heights)!;
                        continue;
                    }

                    if (Math.Abs(candidateSpread - currentSpread) <= 1e-6 &&
                        EvaluateHeights(problem, plan, heights) is { } candidateQuality &&
                        SurfaceAwareOptimizer.CompareQuality(candidateQuality, currentQuality) < 0)
                    {
                        currentQuality = candidateQuality;
                        continue;
                    }

                    if (rng.Next(2000) == 0 &&
                        EvaluateHeights(problem, plan, heights) is { } kickedQuality)
                    {
                        currentSpread = candidateSpread;
                        currentQuality = kickedQuality;
                        continue;
                    }

                    assignment[b].RemoveAt(assignment[b].Count - 1);
                    assignment[a].Insert(brickPosition, brickIndex);
                    heights[a] += brickHeight;
                    heights[b] -= brickHeight;
                }
                else
                {
                    // Swap two bricks of different heights.
                    if (assignment[a].Count == 0 || assignment[b].Count == 0)
                    {
                        continue;
                    }

                    var ia = rng.Next(assignment[a].Count);
                    var ib = rng.Next(assignment[b].Count);
                    var brickA = assignment[a][ia];
                    var brickB = assignment[b][ib];
                    var heightA = bricks[brickA].Height;
                    var heightB = bricks[brickB].Height;
                    if (heightA == heightB)
                    {
                        continue;
                    }

                    var limitA = problem.Pallets[plan.Slots[a].PalletIndex].MaxHeight;
                    var limitB = problem.Pallets[plan.Slots[b].PalletIndex].MaxHeight;
                    var newA = heights[a] - heightA + heightB;
                    var newB = heights[b] - heightB + heightA;
                    if (newA > limitA || newB > limitB)
                    {
                        continue;
                    }

                    if (!IsColumnOrderableReplaced(assignment[a], ia, brickB, bricks) ||
                        !IsColumnOrderableReplaced(assignment[b], ib, brickA, bricks))
                    {
                        continue;
                    }

                    var oldA = heights[a];
                    var oldB = heights[b];
                    assignment[a][ia] = brickB;
                    assignment[b][ib] = brickA;
                    heights[a] = newA;
                    heights[b] = newB;
                    var candidateSpread = HeightSpread(plan, heights);
                    if (candidateSpread < currentSpread - 1e-6)
                    {
                        currentSpread = candidateSpread;
                        currentQuality = EvaluateHeights(problem, plan, heights)!;
                        continue;
                    }

                    if (Math.Abs(candidateSpread - currentSpread) <= 1e-6 &&
                        EvaluateHeights(problem, plan, heights) is { } candidateQuality &&
                        SurfaceAwareOptimizer.CompareQuality(candidateQuality, currentQuality) < 0)
                    {
                        currentQuality = candidateQuality;
                        continue;
                    }

                    if (rng.Next(2000) == 0 &&
                        EvaluateHeights(problem, plan, heights) is { } kickedQuality)
                    {
                        currentSpread = candidateSpread;
                        currentQuality = kickedQuality;
                        continue;
                    }

                    assignment[a][ia] = brickA;
                    assignment[b][ib] = brickB;
                    heights[a] = oldA;
                    heights[b] = oldB;
                }
            }

            if (assignment.Any(slot => slot.Count == 0))
            {
                continue;
            }

            PolishAssignment(problem, plan, bricks, slotsByClass, assignment, heights);
            var quality = EvaluateHeights(problem, plan, heights);
            if (quality is null)
            {
                continue;
            }

            if (bestQuality is null ||
                SurfaceAwareOptimizer.CompareQuality(quality, bestQuality) < 0)
            {
                bestQuality = quality;
                best = assignment;
            }
        }

        return best;
    }

    /// <summary>
    /// Deterministic steepest-descent polish of a bumpy height partition: repeatedly applies the
    /// best single-brick move or swap between columns of the same class on one pallet while the
    /// area-weighted height dispersion decreases. This evens the front before the final quality
    /// comparison without touching the chunk order (bricks are ordered by chunk on emission).
    /// </summary>
    private static void PolishAssignment(
        PalletizationProblem problem,
        PlanCandidate plan,
        List<ColumnBrick> bricks,
        int[][] slotsByClass,
        List<int>[] assignment,
        int[] heights)
    {
        const int maxSteps = 128;
        var slotAreas = new double[plan.Slots.Length];
        var palletAreas = new double[plan.UsedPallets];
        var sumAH = new double[plan.UsedPallets];
        var sumAH2 = new double[plan.UsedPallets];
        for (var s = 0; s < plan.Slots.Length; s++)
        {
            var slot = plan.Slots[s];
            var area = (double)slot.Width * slot.Depth;
            slotAreas[s] = area;
            palletAreas[slot.PalletIndex] += area;
            sumAH[slot.PalletIndex] += area * heights[s];
            sumAH2[slot.PalletIndex] += area * heights[s] * heights[s];
        }

        var currentSpread = 0.0;
        for (var p = 0; p < plan.UsedPallets; p++)
        {
            currentSpread += sumAH2[p] - sumAH[p] * sumAH[p] / palletAreas[p];
        }

        for (var step = 0; step < maxSteps; step++)
        {
            var bestSpread = currentSpread - 1e-6;
            var bestMove = false;
            var bestSwap = false;
            var bestA = -1;
            var bestB = -1;
            var bestIa = -1;
            var bestIb = -1;
            var bestHeightA = 0;

            for (var c = 0; c < slotsByClass.Length; c++)
            {
                var classSlots = slotsByClass[c];
                for (var ai = 0; ai < classSlots.Length; ai++)
                {
                    var a = classSlots[ai];
                    for (var bi = ai + 1; bi < classSlots.Length; bi++)
                    {
                        var b = classSlots[bi];
                        var palletIndex = plan.Slots[a].PalletIndex;
                        if (palletIndex != plan.Slots[b].PalletIndex)
                        {
                            continue;
                        }

                        var palletLimit = problem.Pallets[palletIndex].MaxHeight;
                        var areaA = slotAreas[a];
                        var areaB = slotAreas[b];
                        var palletArea = palletAreas[palletIndex];
                        var oldPalletSpread = sumAH2[palletIndex] -
                                              sumAH[palletIndex] * sumAH[palletIndex] / palletArea;
                        var baseSpread = currentSpread - oldPalletSpread;
                        var hA = heights[a];
                        var hB = heights[b];
                        // Move one brick from a to b.
                        if (assignment[a].Count > 1)
                        {
                            for (var ia = 0; ia < assignment[a].Count; ia++)
                            {
                                var brickHeight = bricks[assignment[a][ia]].Height;
                                var newA = hA - brickHeight;
                                var newB = hB + brickHeight;
                                if (newB > palletLimit || newA <= 0)
                                {
                                    continue;
                                }

                                var newAH = sumAH[palletIndex] +
                                            areaA * (newA - hA) + areaB * (newB - hB);
                                var newAH2 = sumAH2[palletIndex] +
                                             areaA * ((double)newA * newA - hA * hA) +
                                             areaB * ((double)newB * newB - hB * hB);
                                var spread = baseSpread + newAH2 - newAH * newAH / palletArea;
                                if (spread < bestSpread &&
                                    IsColumnOrderableWithout(assignment[a], ia, bricks) &&
                                    IsColumnOrderableWith(assignment[b], assignment[a][ia], bricks))
                                {
                                    bestSpread = spread;
                                    bestMove = true;
                                    bestSwap = false;
                                    bestA = a;
                                    bestB = b;
                                    bestIa = ia;
                                    bestHeightA = brickHeight;
                                }
                            }
                        }

                        // Swap one brick between a and b.
                        for (var ia = 0; ia < assignment[a].Count; ia++)
                        {
                            var heightA = bricks[assignment[a][ia]].Height;
                            for (var ib = 0; ib < assignment[b].Count; ib++)
                            {
                                var heightB = bricks[assignment[b][ib]].Height;
                                if (heightA == heightB)
                                {
                                    continue;
                                }

                                var newA = hA - heightA + heightB;
                                var newB = hB - heightB + heightA;
                                if (newA > palletLimit || newB > palletLimit || newA <= 0 || newB <= 0)
                                {
                                    continue;
                                }

                                var newAH = sumAH[palletIndex] +
                                            areaA * (newA - hA) + areaB * (newB - hB);
                                var newAH2 = sumAH2[palletIndex] +
                                             areaA * ((double)newA * newA - hA * hA) +
                                             areaB * ((double)newB * newB - hB * hB);
                                var spread = baseSpread + newAH2 - newAH * newAH / palletArea;
                                if (spread < bestSpread &&
                                    IsColumnOrderableReplaced(
                                        assignment[a],
                                        ia,
                                        assignment[b][ib],
                                        bricks) &&
                                    IsColumnOrderableReplaced(
                                        assignment[b],
                                        ib,
                                        assignment[a][ia],
                                        bricks))
                                {
                                    bestSpread = spread;
                                    bestMove = false;
                                    bestSwap = true;
                                    bestA = a;
                                    bestB = b;
                                    bestIa = ia;
                                    bestIb = ib;
                                }
                            }
                        }
                    }
                }
            }

            if (!bestSwap && !bestMove)
            {
                break;
            }

            var pallet = plan.Slots[bestA].PalletIndex;
            var oldBestA = heights[bestA];
            var oldBestB = heights[bestB];
            int newBestA;
            int newBestB;
            if (bestMove)
            {
                var brickIndex = assignment[bestA][bestIa];
                assignment[bestA].RemoveAt(bestIa);
                assignment[bestB].Add(brickIndex);
                newBestA = oldBestA - bestHeightA;
                newBestB = oldBestB + bestHeightA;
            }
            else
            {
                var brickA = assignment[bestA][bestIa];
                var brickB = assignment[bestB][bestIb];
                assignment[bestA][bestIa] = brickB;
                assignment[bestB][bestIb] = brickA;
                var heightA = bricks[brickA].Height;
                var heightB = bricks[brickB].Height;
                newBestA = oldBestA + heightB - heightA;
                newBestB = oldBestB + heightA - heightB;
            }

            heights[bestA] = newBestA;
            heights[bestB] = newBestB;
            sumAH[pallet] += slotAreas[bestA] * (newBestA - oldBestA) +
                             slotAreas[bestB] * (newBestB - oldBestB);
            sumAH2[pallet] += slotAreas[bestA] * ((double)newBestA * newBestA - oldBestA * oldBestA) +
                              slotAreas[bestB] * ((double)newBestB * newBestB - oldBestB * oldBestB);
            currentSpread = bestSpread;
        }
    }

    /// <summary>
    /// Area-weighted dispersion of column heights around each pallet's mean height. Minimizing
    /// it drives all columns of a pallet toward one common top; the final selection still uses
    /// the specification priority through <see cref="SurfaceAwareOptimizer.CompareQuality"/>.
    /// </summary>
    private static double HeightSpread(PlanCandidate plan, int[] heights)
    {
        var total = 0.0;
        for (var p = 0; p < plan.UsedPallets; p++)
        {
            double area = 0;
            double sumAH = 0;
            double sumAH2 = 0;
            for (var s = 0; s < plan.Slots.Length; s++)
            {
                var slot = plan.Slots[s];
                if (slot.PalletIndex != p)
                {
                    continue;
                }

                var a = (double)slot.Width * slot.Depth;
                var h = heights[s];
                area += a;
                sumAH += a * h;
                sumAH2 += a * h * h;
            }

            if (area > 0)
            {
                total += sumAH2 - sumAH * sumAH / area;
            }
        }

        return total;
    }

    private static int[][] SlotsByClass(PlanCandidate plan, List<BrickClass> classes)
    {
        var lists = new List<int>[classes.Count];
        for (var c = 0; c < lists.Length; c++)
        {
            lists[c] = new List<int>();
        }

        for (var s = 0; s < plan.Slots.Length; s++)
        {
            lists[plan.Slots[s].ClassIndex].Add(s);
        }

        return lists.Select(list => list.ToArray()).ToArray();
    }

    private static SurfaceQualityReport? EvaluateHeights(
        PalletizationProblem problem,
        PlanCandidate plan,
        int[] slotHeights)
    {
        var metrics = new List<PalletSurfaceMetrics>(plan.UsedPallets);
        long totalBounding = 0;
        long totalGap = 0;
        long totalRoof = 0;
        long totalOccupied = 0;
        long totalFootprint = 0;
        long totalPalletArea = 0;
        long totalPalletPerimeter = 0;
        double totalCoveredPerimeter = 0;
        double worstCoverage = double.MaxValue;
        var maxDrop = 0;
        var maxTop = 0;
        var worstDeviation = 0.0;
        var worstDeep = 0.0;

        for (var s = 0; s < plan.Slots.Length; s++)
        {
            if (slotHeights[s] <= 0)
            {
                return null;
            }
        }

        for (var p = 0; p < plan.UsedPallets; p++)
        {
            var pallet = problem.Pallets[p];
            var topHeight = 0;
            var minHeight = int.MaxValue;
            long occupied = 0;
            long footprintArea = 0;
            long coveredPerimeter = 0;
            var minX = int.MaxValue;
            var minY = int.MaxValue;
            var maxX = int.MinValue;
            var maxY = int.MinValue;
            var slotCount = 0;
            for (var s = 0; s < plan.Slots.Length; s++)
            {
                var slot = plan.Slots[s];
                if (slot.PalletIndex != p)
                {
                    continue;
                }

                slotCount++;
                var h = slotHeights[s];
                if (h > topHeight) topHeight = h;
                if (h < minHeight) minHeight = h;
                long area = (long)slot.Width * slot.Depth;
                footprintArea += area;
                occupied += area * h;
                if (slot.X < minX) minX = slot.X;
                if (slot.Y < minY) minY = slot.Y;
                if (slot.X + slot.Width > maxX) maxX = slot.X + slot.Width;
                if (slot.Y + slot.Depth > maxY) maxY = slot.Y + slot.Depth;
                if (slot.X <= 0)
                {
                    coveredPerimeter += slot.Depth;
                }

                if (slot.X + slot.Width >= pallet.Width)
                {
                    coveredPerimeter += slot.Depth;
                }

                if (slot.Y <= 0)
                {
                    coveredPerimeter += slot.Width;
                }

                if (slot.Y + slot.Depth >= pallet.Depth)
                {
                    coveredPerimeter += slot.Width;
                }
            }

            if (slotCount == 0 || topHeight == 0 || topHeight > pallet.MaxHeight)
            {
                return null;
            }

            long lowArea = 0;
            long deepArea = 0;
            for (var s = 0; s < plan.Slots.Length; s++)
            {
                var slot = plan.Slots[s];
                if (slot.PalletIndex != p)
                {
                    continue;
                }

                long area = (long)slot.Width * slot.Depth;
                var drop = topHeight - slotHeights[s];
                if (drop > SurfaceQuality.DefaultTopEpsilonMm) lowArea += area;
                if (drop > SurfaceQuality.DefaultDeepDepressionMm) deepArea += area;
            }

            var roofVolume = footprintArea * topHeight;
            var bboxArea = (long)(maxX - minX) * (maxY - minY);
            var boundingVolume = bboxArea * topHeight;
            var gapVolume = Math.Max(0L, boundingVolume - roofVolume);
            var deviation = (double)lowArea / footprintArea;
            var deep = (double)deepArea / footprintArea;
            var fill = Math.Clamp((double)occupied / roofVolume, 0, 1);
            var palletDrop = topHeight - minHeight;
            var lateralGap = boundingVolume > 0
                ? Math.Clamp((double)gapVolume / boundingVolume, 0, 1)
                : 0.0;
            var palletArea = (long)pallet.Width * pallet.Depth;
            var coverage = palletArea > 0
                ? Math.Clamp((double)footprintArea / palletArea, 0, 1)
                : 0.0;
            var palletPerimeter = 2L * (pallet.Width + pallet.Depth);
            var perimeterCoverage = palletPerimeter > 0
                ? Math.Clamp((double)coveredPerimeter / palletPerimeter, 0, 1)
                : 0.0;
            metrics.Add(new PalletSurfaceMetrics(
                pallet,
                slotCount,
                topHeight,
                minHeight,
                palletDrop,
                footprintArea,
                boundingVolume,
                occupied,
                Math.Clamp(deviation, 0, 1),
                Math.Clamp(deep, 0, 1),
                fill,
                lateralGap,
                coverage,
                perimeterCoverage));

            totalBounding += boundingVolume;
            totalGap += gapVolume;
            totalRoof += roofVolume;
            totalOccupied += occupied;
            totalFootprint += footprintArea;
            totalPalletArea += palletArea;
            totalPalletPerimeter += palletPerimeter;
            totalCoveredPerimeter += perimeterCoverage * palletPerimeter;
            if (coverage < worstCoverage) worstCoverage = coverage;
            if (palletDrop > maxDrop) maxDrop = palletDrop;
            if (topHeight > maxTop) maxTop = topHeight;
            if (deviation > worstDeviation) worstDeviation = deviation;
            if (deep > worstDeep) worstDeep = deep;
        }

        if (metrics.Count == 0)
        {
            return null;
        }

        var aggregateGap = totalBounding > 0
            ? Math.Clamp((double)totalGap / totalBounding, 0, 1)
            : 0.0;
        var aggregateFill = totalRoof > 0 ? Math.Clamp((double)totalOccupied / totalRoof, 0, 1) : 0;
        var aggregateCoverage = totalPalletArea > 0
            ? Math.Clamp((double)totalFootprint / totalPalletArea, 0, 1)
            : 0.0;
        var aggregatePerimeter = totalPalletPerimeter > 0
            ? Math.Clamp(totalCoveredPerimeter / totalPalletPerimeter, 0, 1)
            : 0.0;
        return new SurfaceQualityReport(
            metrics.Count,
            maxDrop,
            Math.Clamp(worstDeviation, 0, 1),
            Math.Clamp(worstDeep, 0, 1),
            aggregateGap,
            1 - aggregateGap,
            aggregateFill,
            1,
            0,
            maxTop,
            metrics,
            worstCoverage == double.MaxValue ? 0 : Math.Clamp(worstCoverage, 0, 1),
            aggregateCoverage,
            aggregatePerimeter);
    }

    private static List<Placement>? EmitCore(
        PalletizationProblem problem,
        PlanCandidate plan,
        List<ColumnBrick> bricks,
        List<int>[] assignment,
        CancellationToken cancellationToken)
    {
        var perPallet = new List<(ItemId ItemId, Orientation Orientation, Vec3 Origin)>[plan.UsedPallets];
        for (var p = 0; p < plan.UsedPallets; p++)
        {
            perPallet[p] = new List<(ItemId, Orientation, Vec3)>();
        }

        for (var s = 0; s < plan.Slots.Length; s++)
        {
            var slot = plan.Slots[s];
            var pallet = problem.Pallets[slot.PalletIndex];
            var z = 0;
            // Chunks are assembled bottom-up: every column stacks its bricks in chunk order
            // (items inside one chunk may be reordered freely to honor stacking tags).
            if (!TryOrderColumn(assignment[s], bricks, out var orderedBricks, buildOrder: true))
            {
                return null;
            }

            foreach (var brickIndex in orderedBricks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var brick = bricks[brickIndex];
                var rotated = false;
                if (brick.Width == slot.Width && brick.Depth == slot.Depth)
                {
                    rotated = false;
                }
                else if (brick.CanRotate && brick.Width == slot.Depth && brick.Depth == slot.Width)
                {
                    rotated = true;
                }
                else
                {
                    return null;
                }

                foreach (var sub in brick.Boxes)
                {
                    Orientation orientation;
                    Vec3 origin;
                    if (!rotated)
                    {
                        orientation = sub.Orientation;
                        origin = new Vec3(slot.X + sub.X, slot.Y + sub.Y, z);
                    }
                    else
                    {
                        var newX = brick.Depth - (sub.Y + sub.Depth);
                        var newY = sub.X;
                        orientation = sub.Width == sub.Depth
                            ? sub.Orientation
                            : SwapOrientation(sub.Orientation);
                        origin = new Vec3(slot.X + newX, slot.Y + newY, z);
                    }

                    var size = problem.Catalog.GetSize(sub.ItemId);
                    var box = OrientationGeometry.Place(size, orientation, origin);
                    if (box.MaxZ > pallet.MaxHeight ||
                        box.Min.X < slot.X || box.Max.X > slot.X + slot.Width ||
                        box.Min.Y < slot.Y || box.Max.Y > slot.Y + slot.Depth)
                    {
                        return null;
                    }

                    perPallet[slot.PalletIndex].Add((sub.ItemId, orientation, origin));
                }

                z += brick.Height;
            }
        }

        var placements = new List<Placement>();
        for (var p = 0; p < plan.UsedPallets; p++)
        {
            var palletId = problem.Pallets[p].Id;
            foreach (var (itemId, orientation, origin) in perPallet[p])
            {
                placements.Add(new Placement(itemId, palletId, orientation, origin));
            }
        }

        return placements;
    }

    private static int ComparePlans(PlanCandidate a, PlanCandidate b)
    {
        var result = a.UsedPallets.CompareTo(b.UsedPallets);
        if (result != 0) return result;
        result = a.Slots.Length.CompareTo(b.Slots.Length);
        if (result != 0) return result;
        for (var i = 0; i < a.CountsKey.Length && i < b.CountsKey.Length; i++)
        {
            result = a.CountsKey[i].CompareTo(b.CountsKey[i]);
            if (result != 0) return result;
        }

        result = a.CountsKey.Length.CompareTo(b.CountsKey.Length);
        if (result != 0) return result;
        for (var i = 0; i < a.ProfilesKey.Length && i < b.ProfilesKey.Length; i++)
        {
            result = a.ProfilesKey[i].CompareTo(b.ProfilesKey[i]);
            if (result != 0) return result;
        }

        return a.Slots.Length.CompareTo(b.Slots.Length);
    }

    internal static Orientation SwapOrientation(Orientation orientation) => orientation switch
    {
        Orientation.WDH => Orientation.DWH,
        Orientation.DWH => Orientation.WDH,
        Orientation.WHD => Orientation.HWD,
        Orientation.HWD => Orientation.WHD,
        Orientation.DHW => Orientation.HDW,
        Orientation.HDW => Orientation.DHW,
        _ => orientation,
    };

    internal sealed class BrickClass
    {
        public int Index { get; set; }
        public int Width { get; }
        public int Depth { get; }
        public List<int> BrickIndices { get; } = new();

        public BrickClass(int index, int width, int depth)
        {
            Index = index;
            Width = width;
            Depth = depth;
        }
    }

    internal sealed record SubBox(
        ItemId ItemId,
        Orientation Orientation,
        int X,
        int Y,
        int Width,
        int Depth);

    internal readonly record struct ColumnBrick(
        int Width,
        int Depth,
        int Height,
        SubBox[] Boxes,
        bool CanRotate,
        int ClassIndex = -1,
        int ChunkIndex = 0,
        bool BlocksAbove = false,
        bool ConflictsWithPeers = false)
    {
        public long Volume => (long)Width * Depth * Height;
    }

    /// <summary>
    /// Stacking restrictions extracted from the active placement rules. A brick with
    /// <see cref="BrickStackFlags.BlocksAbove"/> (for example a food brick) must be the topmost
    /// brick of its column; bricks with <see cref="BrickStackFlags.ConflictsWithPeers"/> (for
    /// example water bricks) cannot be adjacent to another conflicting brick. The conflict flag is
    /// intentionally conservative when several same-tag rules exist, so accepted layouts stay valid.
    /// </summary>
    private readonly record struct BrickStackFlags(bool BlocksAbove, bool ConflictsWithPeers);

    private readonly record struct StackRuleInfo(string[] BlocksAboveTags, string[] SameTagTags)
    {
        public static StackRuleInfo From(RuleSet rules)
        {
            var blocksAbove = rules.PlacementRules
                .OfType<NoStackOnTaggedRule>()
                .Select(rule => rule.RequiredTag)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var sameTag = rules.PlacementRules
                .OfType<NoStackOnSameTagRule>()
                .Select(rule => rule.RequiredTag)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            return new StackRuleInfo(blocksAbove, sameTag);
        }

        public BrickStackFlags Evaluate(PalletizationProblem problem, IReadOnlyList<SubBox> boxes)
        {
            if (BlocksAboveTags.Length == 0 && SameTagTags.Length == 0)
            {
                return default;
            }

            var blocksAbove = false;
            var conflicts = false;
            foreach (var box in boxes)
            {
                var item = problem.Catalog.GetItem(box.ItemId);
                var type = problem.Catalog.GetType(item.TypeId);
                foreach (var tag in BlocksAboveTags)
                {
                    if (type.HasTag(tag) || item.ExtraTags.Contains(tag))
                    {
                        blocksAbove = true;
                        break;
                    }
                }

                if (!conflicts)
                {
                    foreach (var tag in SameTagTags)
                    {
                        if (type.HasTag(tag) || item.ExtraTags.Contains(tag))
                        {
                            conflicts = true;
                            break;
                        }
                    }
                }

                if (blocksAbove && (conflicts || SameTagTags.Length == 0))
                {
                    break;
                }
            }

            return new BrickStackFlags(blocksAbove, conflicts);
        }
    }

    private sealed record SlotPlacement(
        int PalletIndex,
        int X,
        int Y,
        int Width,
        int Depth,
        int ClassIndex);

    private sealed record PalletProfile(int Index, int[] Counts, SlotPlacement[] Slots);

    private sealed record PlanCandidate(
        SlotPlacement[] Slots,
        int UsedPallets,
        int[] CountsKey,
        int[] ProfilesKey);

    /// <summary>Exact rectangle tiler for column slots on a 50 mm grid.</summary>
    private sealed class PalletTiler
    {
        private readonly List<BrickClass> _classes;
        private readonly Dictionary<string, SlotPlacement[]?> _cache = new();

        public PalletTiler(List<BrickClass> classes)
        {
            _classes = classes;
        }

        public bool TryTile(
            int palletWidth,
            int palletDepth,
            int[] counts,
            out SlotPlacement[] slots)
        {
            var key = BuildKey(palletWidth, palletDepth, counts);
            if (_cache.TryGetValue(key, out var cached))
            {
                slots = cached ?? Array.Empty<SlotPlacement>();
                return cached is not null;
            }

            var result = TileCore(palletWidth, palletDepth, counts);
            _cache[key] = result;
            slots = result ?? Array.Empty<SlotPlacement>();
            return result is not null;
        }

        private string BuildKey(int palletWidth, int palletDepth, int[] counts)
        {
            var parts = new List<string>
            {
                palletWidth.ToString(System.Globalization.CultureInfo.InvariantCulture),
                palletDepth.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
            for (var i = 0; i < counts.Length; i++)
            {
                parts.Add(counts[i].ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return string.Join(':', parts);
        }

        private SlotPlacement[]? TileCore(int palletWidth, int palletDepth, int[] counts)
        {
            var totalCells = 0;
            for (var c = 0; c < _classes.Count; c++)
            {
                if (counts[c] == 0)
                {
                    continue;
                }

                totalCells += counts[c] * (_classes[c].Width / Unit) * (_classes[c].Depth / Unit);
            }

            if (totalCells <= 0)
            {
                return null;
            }

            var maxWidthCells = palletWidth / Unit;
            var maxDepthCells = palletDepth / Unit;
            for (var widthCells = 1; widthCells <= maxWidthCells; widthCells++)
            {
                if (totalCells % widthCells != 0)
                {
                    continue;
                }

                var depthCells = totalCells / widthCells;
                if (depthCells <= 0 || depthCells > maxDepthCells)
                {
                    continue;
                }

                var board = new bool[widthCells, depthCells];
                var remaining = (int[])counts.Clone();
                var placed = new List<SlotPlacement>();
                var nodes = 0;
                if (Solve(0, 0))
                {
                    return placed.ToArray();
                }

                bool Solve(int startX, int startY)
                {
                    if (++nodes > MaxTilingNodes)
                    {
                        return false;
                    }

                    var x0 = -1;
                    var y0 = -1;
                    for (var y = startY; y < depthCells && x0 < 0; y++)
                    {
                        var fromX = y == startY ? startX : 0;
                        for (var x = fromX; x < widthCells; x++)
                        {
                            if (!board[x, y])
                            {
                                x0 = x;
                                y0 = y;
                                break;
                            }
                        }
                    }

                    if (x0 < 0)
                    {
                        return true;
                    }

                    for (var c = 0; c < _classes.Count; c++)
                    {
                        if (remaining[c] <= 0)
                        {
                            continue;
                        }

                        var cls = _classes[c];
                        var wCells = cls.Width / Unit;
                        var dCells = cls.Depth / Unit;
                        if (TryPlace(c, wCells, dCells) ||
                            (wCells != dCells && TryPlace(c, dCells, wCells)))
                        {
                            return true;
                        }
                    }

                    return false;

                    bool TryPlace(int classIndex, int w, int d)
                    {
                        if (x0 + w > widthCells || y0 + d > depthCells)
                        {
                            return false;
                        }

                        for (var y = y0; y < y0 + d; y++)
                        {
                            for (var x = x0; x < x0 + w; x++)
                            {
                                if (board[x, y])
                                {
                                    return false;
                                }
                            }
                        }

                        for (var y = y0; y < y0 + d; y++)
                        {
                            for (var x = x0; x < x0 + w; x++)
                            {
                                board[x, y] = true;
                            }
                        }

                        remaining[classIndex]--;
                        placed.Add(new SlotPlacement(
                            0,
                            x0 * Unit,
                            y0 * Unit,
                            w * Unit,
                            d * Unit,
                            classIndex));
                        var nextX = x0 + 1 < widthCells ? x0 + 1 : 0;
                        var nextY = x0 + 1 < widthCells ? y0 : y0 + 1;
                        if (Solve(nextX, nextY))
                        {
                            return true;
                        }

                        placed.RemoveAt(placed.Count - 1);
                        remaining[classIndex]++;
                        for (var y = y0; y < y0 + d; y++)
                        {
                            for (var x = x0; x < x0 + w; x++)
                            {
                                board[x, y] = false;
                            }
                        }

                        return false;
                    }
                }
            }

            return null;
        }
    }
}
