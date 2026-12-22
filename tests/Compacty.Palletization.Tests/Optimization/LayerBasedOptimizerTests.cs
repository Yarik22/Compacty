using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class LayerBasedOptimizerTests
{
    [Fact]
    public void PlacesHomogeneousBoxesInStackedLayers()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var type = TestHelpers.Type("box", 50, 50, 50, orientations: OrientationSet.From(Orientation.WDH));
        var items = Enumerable.Range(1, 8)
            .Select(i => TestHelpers.Item($"i{i}", "box"))
            .ToArray();
        var problem = TestHelpers.Problem(new[] { pallet }, new[] { type }, items);

        var solution = new LayerBasedOptimizer().Optimize(problem, RuleSet.Default);

        Assert.Equal(8, solution.Placements.Count);
        Assert.Empty(solution.Unplaced);
        Assert.Equal(4, solution.Placements.Count(p => p.Origin.Z == 0));
        Assert.Equal(4, solution.Placements.Count(p => p.Origin.Z == 50));
    }

    [Fact]
    public void TallerItemOpensNewLayerAboveShorterLayer()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("low", 40, 40, 20, orientations: OrientationSet.From(Orientation.WDH)),
            TestHelpers.Type("tall", 40, 40, 40, orientations: OrientationSet.From(Orientation.WDH)),
        };
        var items = new[]
        {
            TestHelpers.Item("i1", "low"),
            TestHelpers.Item("i2", "tall"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);

        var solution = new LayerBasedOptimizer().Optimize(problem, RuleSet.Default);

        Assert.Equal(0, Assert.Single(solution.Placements, p => p.ItemId == new ItemId("i1")).Origin.Z);
        Assert.Equal(20, Assert.Single(solution.Placements, p => p.ItemId == new ItemId("i2")).Origin.Z);
        Assert.Empty(solution.Unplaced);
    }

    [Fact]
    public void MixedProblem_IsDeterministicAndProducesValidLayout()
    {
        var problem = MixedProblem();
        var request = TestHelpers.Request(
            problem.ItemTypes,
            problem.Items,
            problem.Settings,
            problem.Pallets);
        var engine = new PalletizationEngine(new LayerBasedOptimizer());

        var first = engine.Solve(request);
        var second = engine.Solve(request);

        Assert.NotEqual(PalletizationStatus.InvalidInput, first.Status);
        Assert.NotEqual(PalletizationStatus.Cancelled, first.Status);
        Assert.Equal(first.Evaluation!.TieBreakKey, second.Evaluation!.TieBreakKey);
        Assert.True(first.Evaluation.PlacedCount > 0);
        TestHelpers.AssertValid(first, request);
    }

    [Fact]
    public void UnplaceableItem_ReportsNoAdmissiblePosition()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var type = TestHelpers.Type("huge", 200, 200, 200);
        var problem = TestHelpers.Problem(
            new[] { pallet },
            new[] { type },
            new[] { TestHelpers.Item("i1", "huge") });

        var solution = new LayerBasedOptimizer().Optimize(problem, RuleSet.Default);

        Assert.Empty(solution.Placements);
        var unplaced = Assert.Single(solution.Unplaced);
        Assert.Equal(UnplacedReasonCode.NoAdmissiblePosition, unplaced.Code);
        Assert.True(unplaced.RejectionCounts[LayerBasedOptimizer.BoundsRejection] > 0);
    }

    [Fact]
    public void Optimize_PropagatesCancellation()
    {
        var problem = MixedProblem();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => new LayerBasedOptimizer().Optimize(problem, RuleSet.Default, cts.Token));
    }

    private static PalletizationProblem MixedProblem()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 120, 100, 120),
            TestHelpers.Pallet("p2", 100, 100, 100),
        };
        var types = new[]
        {
            TestHelpers.Type("t1", 40, 30, 25),
            TestHelpers.Type("t2", 35, 35, 40),
            TestHelpers.Type("t3", 50, 20, 30),
            TestHelpers.Type("t4", 25, 25, 25),
        };
        var items = Enumerable.Range(0, 18)
            .Select(i => TestHelpers.Item($"i{i + 1}", types[i % types.Length].Id.Value))
            .ToArray();
        var settings = TestHelpers.DefaultSettings(
            minSupportRatio: TestHelpers.R(4, 5),
            supportTolerance: TestHelpers.R(1, 20));

        return TestHelpers.Problem(pallets, types, items, settings);
    }
}
