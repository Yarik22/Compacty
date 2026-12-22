using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class BeamSearchOptimizerTests
{
    [Fact]
    public void WidthOne_MatchesGreedy()
    {
        var problem = MixedProblem();
        var greedy = new GreedyExtremePointsOptimizer().Optimize(problem, RuleSet.Default);
        var beam = new BeamSearchOptimizer(beamWidth: 1).Optimize(problem, RuleSet.Default);

        Assert.Equal(greedy.Placements, beam.Placements);
        Assert.Equal(greedy.Unplaced, beam.Unplaced);
        Assert.Equal(greedy.Diagnostics, beam.Diagnostics);
    }

    [Fact]
    public void WidthGreaterThanOne_IsDeterministicAndProducesValidLayout()
    {
        var problem = MixedProblem();
        var request = TestHelpers.Request(
            problem.ItemTypes,
            problem.Items,
            problem.Settings,
            problem.Pallets);
        var engine = new PalletizationEngine(new BeamSearchOptimizer(beamWidth: 3));

        var first = engine.Solve(request);
        var second = engine.Solve(request);

        Assert.NotEqual(PalletizationStatus.InvalidInput, first.Status);
        Assert.NotEqual(PalletizationStatus.Cancelled, first.Status);
        Assert.Equal(first.Evaluation!.TieBreakKey, second.Evaluation!.TieBreakKey);
        Assert.Equal(first.Evaluation.PlacedCount, second.Evaluation.PlacedCount);
        TestHelpers.AssertValid(first, request);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WidthGreaterThanOne_NeverPlacesFewerItemsThanGreedy(int beamWidth)
    {
        var problem = MixedProblem();
        var greedy = new GreedyExtremePointsOptimizer().Optimize(problem, RuleSet.Default);
        var beam = new BeamSearchOptimizer(beamWidth).Optimize(problem, RuleSet.Default);

        Assert.True(
            beam.Placements.Count >= greedy.Placements.Count,
            $"Beam-{beamWidth} placed {beam.Placements.Count} items, greedy placed {greedy.Placements.Count}.");
    }

    [Fact]
    public void WidthGreaterThanOne_UsesInjectedCandidateGenerator()
    {
        var origin = new Vec3(10, 10, 0);
        var problem = TestHelpers.Problem(
            new[] { TestHelpers.Pallet("p1", 100, 80, 100) },
            new[] { TestHelpers.Type("box", 60, 30, 20) },
            new[] { TestHelpers.Item("i1", "box") });
        var optimizer = new BeamSearchOptimizer(
            beamWidth: 2,
            candidateGenerator: new FixedCandidateGenerator(origin));

        var solution = optimizer.Optimize(problem, RuleSet.Default);

        Assert.Equal(origin, Assert.Single(solution.Placements).Origin);
    }

    [Fact]
    public void DefaultEngine_UsesBeamSearchWithDefaultWidth()
    {
        var problem = MixedProblem();
        var request = TestHelpers.Request(
            problem.ItemTypes,
            problem.Items,
            problem.Settings,
            problem.Pallets);

        var defaultResult = new PalletizationEngine().Solve(request);
        var beamResult = new PalletizationEngine(
            new BeamSearchOptimizer(BeamSearchOptimizer.DefaultBeamWidth)).Solve(request);

        Assert.Equal(4, BeamSearchOptimizer.DefaultBeamWidth);
        Assert.Equal(beamResult.Evaluation!.TieBreakKey, defaultResult.Evaluation!.TieBreakKey);
        Assert.Equal(beamResult.Evaluation.PlacedCount, defaultResult.Evaluation.PlacedCount);
    }

    [Fact]
    public void Constructor_RejectsNonPositiveBeamWidth()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BeamSearchOptimizer(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BeamSearchOptimizer(-1));
    }

    [Fact]
    public void Optimize_PropagatesCancellation()
    {
        var problem = MixedProblem();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => new BeamSearchOptimizer(beamWidth: 2).Optimize(problem, RuleSet.Default, cts.Token));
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

    private sealed class FixedCandidateGenerator(Vec3 origin) : ICandidateGenerator
    {
        public void Generate(
            PalletSpec pallet,
            Size3 orientedSize,
            int overhangToleranceMm,
            IReadOnlyList<Vec3> extremePoints,
            IReadOnlySet<Vec3> extremePointSet,
            IReadOnlyCollection<int> zLevels,
            List<Vec3> destination) =>
            destination.Add(origin);
    }
}
