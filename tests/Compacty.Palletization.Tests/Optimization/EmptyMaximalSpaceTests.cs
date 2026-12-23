using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class EmptyMaximalSpaceTests
{
    [Fact]
    public void State_EmptySpaces_StartAsContainerWithTolerances()
    {
        var state = new PalletSearchState(
            TestHelpers.Pallet("p1", 100, 80, 100),
            overhangTolerance: 10,
            heightTolerance: 5,
            trackEmptySpaces: true);

        var space = Assert.Single(state.EmptySpaces);
        Assert.Equal(new Vec3(-10, -10, 0), space.Min);
        Assert.Equal(new Vec3(110, 90, 105), space.Max);
    }

    [Fact]
    public void State_AddingBoxAtCorner_LeavesThreeMaximalSpaces()
    {
        var state = new PalletSearchState(
            TestHelpers.Pallet("p1", 100, 80, 100),
            overhangTolerance: 0,
            heightTolerance: 0,
            trackEmptySpaces: true);
        state.Add(new PlacedBox(
            new ItemId("i1"),
            new Box3(0, 0, 0, 40, 20, 10)));

        Assert.Equal(3, state.EmptySpaces.Count);
        Assert.Contains(state.EmptySpaces, s => s.Min == new Vec3(40, 0, 0) && s.Max == new Vec3(100, 80, 100));
        Assert.Contains(state.EmptySpaces, s => s.Min == new Vec3(0, 20, 0) && s.Max == new Vec3(100, 80, 100));
        Assert.Contains(state.EmptySpaces, s => s.Min == new Vec3(0, 0, 10) && s.Max == new Vec3(100, 80, 100));
    }

    [Fact]
    public void State_SplittingAndPruning_WithCenteredBox_LeavesSixMaximalSpaces()
    {
        var state = new PalletSearchState(
            TestHelpers.Pallet("p1", 100, 80, 100),
            overhangTolerance: 0,
            heightTolerance: 0,
            trackEmptySpaces: true);
        state.Add(new PlacedBox(
            new ItemId("i1"),
            new Box3(20, 20, 20, 40, 40, 40)));

        Assert.Equal(6, state.EmptySpaces.Count);
        Assert.Equal(state.EmptySpaces.Count, state.EmptySpaces.Distinct().Count());
        Assert.DoesNotContain(state.EmptySpaces, space => BoxGeometry.Overlaps(space, new Box3(20, 20, 20, 40, 40, 40)));
    }

    [Fact]
    public void State_Clone_CopiesEmptySpacesIndependently()
    {
        var state = new PalletSearchState(
            TestHelpers.Pallet("p1", 100, 80, 100),
            overhangTolerance: 0,
            heightTolerance: 0,
            trackEmptySpaces: true);
        state.Add(new PlacedBox(new ItemId("i1"), new Box3(0, 0, 0, 40, 20, 10)));
        var clone = state.Clone();

        clone.Add(new PlacedBox(new ItemId("i2"), new Box3(40, 0, 0, 60, 20, 10)));

        Assert.Equal(3, state.EmptySpaces.Count);
        Assert.Equal(3, clone.EmptySpaces.Count);
        Assert.Contains(clone.EmptySpaces, s => s.Min == new Vec3(60, 0, 0));
        Assert.DoesNotContain(state.EmptySpaces, s => s.Min == new Vec3(60, 0, 0));
    }

    [Fact]
    public void Heuristic_ResidualSpaceVolume_UsesSmallestContainingSpace()
    {
        var state = new PalletSearchState(
            TestHelpers.Pallet("p1", 100, 100, 100),
            overhangTolerance: 0,
            heightTolerance: 0,
            trackEmptySpaces: true);
        state.Add(new PlacedBox(new ItemId("i1"), new Box3(0, 0, 0, 50, 50, 10)));

        var inTopSpace = new Box3(0, 0, 10, 50, 50, 20);
        var inRightSpace = new Box3(50, 0, 0, 100, 50, 10);

        Assert.Equal(100L * 100 * 90 - 50L * 50 * 10, SearchHeuristics.ComputeResidualSpaceVolume(state, inTopSpace));
        Assert.Equal(50L * 100 * 100 - 50L * 50 * 10, SearchHeuristics.ComputeResidualSpaceVolume(state, inRightSpace));
        Assert.Equal(long.MaxValue, SearchHeuristics.ComputeResidualSpaceVolume(state, new Box3(0, 0, 0, 5, 5, 5)));
    }

    [Fact]
    public void Generator_EmitsFourBottomCornersOfFittingSpacesAndSkipsTooSmallSpaces()
    {
        var generator = new EmptyMaximalSpaceCandidateGenerator();
        var pallet = TestHelpers.Pallet("p1", 100, 80, 100);
        var spaces = new[]
        {
            new Box3(0, 0, 0, 60, 40, 30),
            new Box3(60, 0, 0, 80, 20, 5),
        };
        var destination = new List<Vec3> { new Vec3(30, 0, 0) };

        generator.Generate(pallet, new Size3(30, 20, 10), 0, spaces, destination);

        Assert.Equal(4, destination.Count);
        Assert.Contains(new Vec3(0, 0, 0), destination);
        Assert.Contains(new Vec3(30, 20, 0), destination);
        Assert.Equal(destination.Count, destination.Distinct().Count());
    }

    [Fact]
    public void EmsGenerator_WithGreedyAndBeamWidthOne_MatchesAndProducesValidLayout()
    {
        var types = new[] { TestHelpers.Type("box", 50, 50, 50, OrientationSet.From(Orientation.WDH)) };
        var items = TestHelpers.ItemsOfType("box", 8);
        var pallets = new[] { TestHelpers.Pallet("p1", 100, 100, 100) };
        var problem = TestHelpers.Problem(pallets, types, items);
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var greedy = new GreedyExtremePointsOptimizer(new EmptyMaximalSpaceCandidateGenerator())
            .Optimize(problem, RuleSet.Default);
        var beam = new BeamSearchOptimizer(
                beamWidth: 1,
                candidateGenerator: new EmptyMaximalSpaceCandidateGenerator())
            .Optimize(problem, RuleSet.Default);

        Assert.Equal(8, greedy.Placements.Count);
        Assert.Empty(greedy.Unplaced);
        Assert.Equal(greedy.Placements, beam.Placements);
        Assert.Equal(greedy.Unplaced, beam.Unplaced);
        Assert.Equal(greedy.Diagnostics, beam.Diagnostics);
        var result = new PalletizationEngine(
                new GreedyExtremePointsOptimizer(new EmptyMaximalSpaceCandidateGenerator()))
            .Solve(request);
        TestHelpers.AssertValid(result, request);
    }

    [Fact]
    public void DefaultOptimizers_UseEmsGenerator()
    {
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(
            new BeamSearchOptimizer().CandidateGenerator);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(
            new GreedyExtremePointsOptimizer().CandidateGenerator);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(
            new LayerBasedOptimizer().CandidateGenerator);
    }

    [Fact]
    public void EmsBeamPortfolio_IsDeterministicAndValid()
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
        var request = TestHelpers.Request(
            types,
            items,
            settings: TestHelpers.DefaultSettings(
                minSupportRatio: TestHelpers.R(4, 5),
                supportTolerance: TestHelpers.R(1, 20)),
            pallets: pallets);
        var engine = new PalletizationEngine(
            new BeamSearchOptimizer(beamWidth: 3, new EmptyMaximalSpaceCandidateGenerator()));

        var first = engine.Solve(request);
        var second = engine.Solve(request);

        Assert.NotEqual(PalletizationStatus.InvalidInput, first.Status);
        Assert.NotEqual(PalletizationStatus.Cancelled, first.Status);
        Assert.Equal(first.Evaluation!.TieBreakKey, second.Evaluation!.TieBreakKey);
        Assert.Equal(first.Evaluation.PlacedCount, second.Evaluation.PlacedCount);
        Assert.True(first.Evaluation.PlacedCount > 0);
        TestHelpers.AssertValid(first, request);
    }
}
