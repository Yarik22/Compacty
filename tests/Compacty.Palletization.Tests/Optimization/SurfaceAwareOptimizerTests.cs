using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class SurfaceAwareOptimizerTests
{
    [Fact]
    public void FlatSinglePalletFits_OnePallet_UprightOrientations_NoDepressions()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1800),
            TestHelpers.Pallet("p2", 1200, 800, 1800),
        };
        var types = new[] { TestHelpers.Type("box", 400, 300, 200) };
        var items = TestHelpers.ItemsOfType("box", 6);
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(6, result.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(result, request);
        Assert.False(result.FinalLayout!.Pallets[0].IsEmpty);
        Assert.True(result.FinalLayout.Pallets[1].IsEmpty);
        Assert.Equal(1, result.Evaluation.Aggregate.UsedPalletCount);
        Assert.All(
            result.FinalLayout.AllPlacements,
            p => Assert.Contains(p.Orientation, new[] { Orientation.WDH, Orientation.DWH }));
        var geometry = result.FinalLayout.AllPlacements.Select(p =>
        {
            var size = types[0].Size;
            var oriented = Compacty.Palletization.Geometry.OrientationGeometry.Place(size, p.Orientation, p.Origin);
            return oriented;
        }).ToArray();
        Assert.All(geometry, b => Assert.Equal(0, b.MinZ));
        Assert.Single(geometry.Select(b => b.MaxZ).Distinct());
    }

    [Fact]
    public void InternalReorder_PlacesLargeItemFirst_WhenInputStartsWithSmallItem()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 600, 400, 700) };
        var types = new[]
        {
            TestHelpers.Type("small", 300, 200, 100),
            TestHelpers.Type("big", 600, 400, 100),
        };
        var items = new[]
        {
            TestHelpers.Item("s1", "small"),
            TestHelpers.Item("b1", "big"),
            TestHelpers.Item("s2", "small"),
        };
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(3, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        TestHelpers.AssertValid(result, request);
        var big = result.FinalLayout!.AllPlacements.Single(p => p.ItemId == new ItemId("b1"));
        Assert.Equal(0, big.Origin.Z);
        Assert.Contains(result.FinalLayout.AllPlacements, p => p.Origin.Z > 0);
    }

    [Fact]
    public void PickingPlan_KeepsInputOrder_AfterInternalReorder()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 600, 400, 700) };
        var types = new[]
        {
            TestHelpers.Type("small", 300, 200, 100),
            TestHelpers.Type("big", 600, 400, 100),
        };
        var items = new[]
        {
            TestHelpers.Item("s1", "small"),
            TestHelpers.Item("b1", "big"),
            TestHelpers.Item("s2", "small"),
        };
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.Equal(new[] { new ItemId("s1"), new ItemId("b1"), new ItemId("s2") }, TestHelpers.PickedItemIds(result).ToArray());
    }

    [Fact]
    public void DefaultAutoOrientations_AreUpright_ExplicitListIsRespected()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 1200, 800, 1800) };

        var implicitType = TestHelpers.Type("implicit", 400, 300, 200);
        var implicitItems = TestHelpers.ItemsOfType("implicit", 2);
        var implicitRequest = TestHelpers.Request(new[] { implicitType }, implicitItems, pallets: pallets);
        var implicitResult = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(implicitRequest);
        Assert.Equal(PalletizationStatus.Solved, implicitResult.Status);
        Assert.All(
            implicitResult.FinalLayout!.AllPlacements,
            p => Assert.Contains(p.Orientation, new[] { Orientation.WDH, Orientation.DWH }));

        var explicitType = TestHelpers.Type("explicit", 600, 400, 200, OrientationSet.From(Orientation.WHD));
        var explicitItems = new[] { TestHelpers.Item("e1", "explicit") };
        var explicitRequest = TestHelpers.Request(new[] { explicitType }, explicitItems, pallets: pallets);
        var explicitResult = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(explicitRequest);
        Assert.Equal(PalletizationStatus.Solved, explicitResult.Status);
        Assert.Equal(Orientation.WHD, Assert.Single(explicitResult.FinalLayout!.AllPlacements).Orientation);
    }

    [Fact]
    public void Rules_AreRespected_FragileStaysUprightAndFoodNotStackedOn()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 1200, 800, 1800) };
        var types = new[]
        {
            TestHelpers.Type("fragile", 400, 300, 200, OrientationSet.All, tags: new[] { "fragile" }),
            TestHelpers.Type("food", 400, 300, 200, tags: new[] { "food" }),
        };
        var items = new[]
        {
            TestHelpers.Item("f1", "fragile"),
            TestHelpers.Item("f2", "fragile"),
            TestHelpers.Item("food1", "food"),
        };
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.NotEqual(PalletizationStatus.InvalidInput, result.Status);
        TestHelpers.AssertValid(result, request);
        Assert.All(
            result.FinalLayout!.AllPlacements.Where(p => p.ItemId.Value.StartsWith("f", StringComparison.Ordinal)),
            p => Assert.Contains(p.Orientation, new[] { Orientation.WDH, Orientation.DWH }));
        var foodBox = Compacty.Palletization.Geometry.OrientationGeometry.Place(
            types[1].Size,
            result.FinalLayout.AllPlacements.Single(p => p.ItemId == new ItemId("food1")).Orientation,
            result.FinalLayout.AllPlacements.Single(p => p.ItemId == new ItemId("food1")).Origin);
        Assert.DoesNotContain(
            result.FinalLayout.AllPlacements.Where(p => p.ItemId.Value.StartsWith("f", StringComparison.Ordinal)),
            p =>
            {
                var size = types[0].Size;
                var box = Compacty.Palletization.Geometry.OrientationGeometry.Place(size, p.Orientation, p.Origin);
                return box.MinX < foodBox.MaxX && foodBox.MinX < box.MaxX &&
                       box.MinY < foodBox.MaxY && foodBox.MinY < box.MaxY &&
                       box.MinZ == foodBox.MaxZ;
            });
    }

    [Fact]
    public void LocalSearch_RelocatesTopmostBoxToLevelColumns()
    {
        var pallet = TestHelpers.Pallet("p1", 1200, 800, 1000);
        var types = new[]
        {
            TestHelpers.Type("tall", 300, 200, 300, OrientationSet.From(Orientation.WDH)),
            TestHelpers.Type("mid", 300, 200, 200, OrientationSet.From(Orientation.WDH)),
            TestHelpers.Type("cap", 300, 200, 100, OrientationSet.From(Orientation.WDH)),
        };
        var items = new[]
        {
            TestHelpers.Item("a", "tall"),
            TestHelpers.Item("b", "mid"),
            TestHelpers.Item("c", "cap"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var initial = new PlacementSolution(
            new[]
            {
                TestHelpers.Place("a", "p1", 0, 0, 0),
                TestHelpers.Place("b", "p1", 300, 0, 0),
                TestHelpers.Place("c", "p1", 0, 0, 300),
            },
            Array.Empty<UnplacedItem>(),
            new OptimizationDiagnostics(0, 3, 3));

        var improved = new SurfaceLocalSearch(
                problem,
                RuleSet.Default,
                new EmptyMaximalSpaceCandidateGenerator())
            .Improve(initial, CancellationToken.None);

        Assert.Equal(3, improved.Placements.Count);
        var cap = improved.Placements.Single(p => p.ItemId == new ItemId("c"));
        Assert.Equal(300, cap.Origin.X);
        Assert.Equal(0, cap.Origin.Y);
        Assert.Equal(200, cap.Origin.Z);
        var initialQuality = Evaluate(problem, initial);
        var improvedQuality = Evaluate(problem, improved);
        Assert.True(SurfaceAwareOptimizer.CompareQuality(improvedQuality, initialQuality) < 0);
    }

    [Fact]
    public void Portfolio_DoesNotWorsenSingleRun_AndIsDeterministic()
    {
        var pallet = TestHelpers.Pallet("p1", 1200, 800, 1800);
        var types = new[]
        {
            TestHelpers.Type("a", 400, 300, 200),
            TestHelpers.Type("b", 300, 200, 150),
        };
        var items = Enumerable.Range(0, 8)
            .Select(i => TestHelpers.Item($"i{i + 1}", i % 2 == 0 ? "a" : "b"))
            .ToArray();
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var runs = SurfaceAwareOptimizer.PortfolioRuns();
        Assert.True(runs.Length > 1);

        var first = SurfaceAwareOptimizer.Run(
            problem,
            RuleSet.Default,
            runs[0],
            new EmptyMaximalSpaceCandidateGenerator(),
            CancellationToken.None);
        var optimized = new SurfaceAwareOptimizer().Optimize(problem, RuleSet.Default);
        var again = new SurfaceAwareOptimizer().Optimize(problem, RuleSet.Default);

        var firstQuality = SurfaceAwareOptimizer.EvaluateSolution(problem, first);
        var optimizedQuality = SurfaceAwareOptimizer.EvaluateSolution(problem, optimized);
        Assert.True(SurfaceAwareOptimizer.CompareQuality(optimizedQuality, firstQuality) <= 0);
        Assert.Equal(
            optimized.Placements.Select(p => (p.ItemId, p.PalletId, p.Orientation, p.Origin)),
            again.Placements.Select(p => (p.ItemId, p.PalletId, p.Orientation, p.Origin)));
    }

    [Fact]
    public void Portfolio_ImprovesFlatnessOverSingleStart_OnMixedHeights()
    {
        var pallet = TestHelpers.Pallet("p1", 1200, 800, 1800);
        var types = new[]
        {
            TestHelpers.Type("tall", 400, 300, 200),
            TestHelpers.Type("small", 300, 200, 100),
        };
        var items = new List<Item>();
        for (var i = 0; i < 4; i++)
        {
            items.Add(TestHelpers.Item($"t{i + 1}", "tall"));
        }

        for (var i = 0; i < 8; i++)
        {
            items.Add(TestHelpers.Item($"s{i + 1}", "small"));
        }

        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var runs = SurfaceAwareOptimizer.PortfolioRuns();
        var single = SurfaceAwareOptimizer.Run(
            problem,
            RuleSet.Default,
            runs[0],
            new EmptyMaximalSpaceCandidateGenerator(),
            CancellationToken.None);
        var optimized = new SurfaceAwareOptimizer().Optimize(problem, RuleSet.Default);
        var again = new SurfaceAwareOptimizer().Optimize(problem, RuleSet.Default);
        var singleQuality = Evaluate(problem, single);
        var optimizedQuality = Evaluate(problem, optimized);

        Assert.True(SurfaceAwareOptimizer.CompareQuality(optimizedQuality, singleQuality) < 0);
        Assert.Equal(0, optimizedQuality.MaxDropMm);
        Assert.Equal(0.0, optimizedQuality.WorstTopDeviation);
        Assert.Equal(0.0, optimizedQuality.LateralGapRatio);
        Assert.True(optimizedQuality.Fill >= 0.99);
        Assert.Equal(1, optimizedQuality.UsedPalletCount);
        Assert.Equal(
            optimized.Placements.Select(p => (p.ItemId, p.PalletId, p.Orientation, p.Origin)),
            again.Placements.Select(p => (p.ItemId, p.PalletId, p.Orientation, p.Origin)));

        var request = TestHelpers.Request(types, items, pallets: new[] { pallet });
        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);
        Assert.Equal(PalletizationStatus.Solved, result.Status);
        TestHelpers.AssertValid(result, request);
    }

    [Fact]
    public void ColumnPortfolio_KeepsRulesAndAllItems_OnLargerMixedSet()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1800),
            TestHelpers.Pallet("p2", 1200, 800, 1800),
        };
        var types = new[]
        {
            TestHelpers.Type("food", 400, 300, 150, tags: new[] { "food" }),
            TestHelpers.Type("fragile", 300, 200, 100, tags: new[] { "fragile" }),
            TestHelpers.Type("plain", 300, 200, 100),
        };
        var items = new List<Item>();
        for (var i = 0; i < 6; i++)
        {
            items.Add(TestHelpers.Item($"f{i + 1}", "food"));
            items.Add(TestHelpers.Item($"g{i + 1}", "fragile"));
            items.Add(TestHelpers.Item($"p{i + 1}", "plain"));
        }

        var request = TestHelpers.Request(types, items, pallets: pallets);
        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(18, result.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(result, request);
    }

    [Fact]
    public void Optimize_IsDeterministic_AndHonorsCancellation()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 1200, 800, 1800) };
        var types = new[]
        {
            TestHelpers.Type("a", 400, 300, 200),
            TestHelpers.Type("b", 300, 200, 150),
        };
        var items = Enumerable.Range(0, 8)
            .Select(i => TestHelpers.Item($"i{i + 1}", i % 2 == 0 ? "a" : "b"))
            .ToArray();
        var request = TestHelpers.Request(types, items, pallets: pallets);
        var optimizer = new SurfaceAwareOptimizer();

        var first = new PalletizationEngine(optimizer).Solve(request);
        var second = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.Equal(first.Evaluation!.TieBreakKey, second.Evaluation!.TieBreakKey);
        Assert.Equal(
            first.FinalLayout!.AllPlacements.Select(p => (p.ItemId, p.PalletId, p.Orientation, p.Origin)),
            second.FinalLayout!.AllPlacements.Select(p => (p.ItemId, p.PalletId, p.Orientation, p.Origin)));

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var cancelled = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request, cts.Token);
        Assert.Equal(PalletizationStatus.Cancelled, cancelled.Status);
        var problem = TestHelpers.Problem(pallets, types, items);
        Assert.Throws<OperationCanceledException>(
            () => optimizer.Optimize(problem, RuleSet.Default, cts.Token));
    }

    private static SurfaceQualityReport Evaluate(
        PalletizationProblem problem,
        PlacementSolution solution)
    {
        var boxesByPallet = new List<Geometry.Box3>[problem.Pallets.Count];
        for (var i = 0; i < boxesByPallet.Length; i++)
        {
            boxesByPallet[i] = new List<Geometry.Box3>();
        }

        var palletIndex = problem.Pallets
            .Select((pallet, index) => (pallet.Id, index))
            .ToDictionary(pair => pair.Id, pair => pair.index);
        foreach (var placement in solution.Placements)
        {
            var size = problem.Catalog.GetSize(placement.ItemId);
            var box = Geometry.OrientationGeometry.Place(size, placement.Orientation, placement.Origin);
            boxesByPallet[palletIndex[placement.PalletId]].Add(box);
        }

        return SurfaceQuality.Evaluate(
            problem.Pallets,
            boxesByPallet.Select(list => (IReadOnlyList<Geometry.Box3>)list).ToArray());
    }
}
