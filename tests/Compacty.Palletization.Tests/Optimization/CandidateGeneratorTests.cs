using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class CandidateGeneratorTests
{
    [Fact]
    public void ExtremePointCandidateGenerator_PreservesExtremePointThenWallAnchorOrder()
    {
        var generator = new ExtremePointCandidateGenerator();
        var pallet = TestHelpers.Pallet("p1", 100, 80, 100);
        var extremePoints = new[] { Vec3.Zero, new Vec3(60, 0, 0) };
        var extremePointSet = extremePoints.ToHashSet();

        var candidates = new List<Vec3>();
        generator.Generate(
            pallet,
            new Size3(60, 30, 20),
            overhangToleranceMm: 0,
            extremePoints,
            extremePointSet,
            new[] { 0, 20 },
            candidates);

        Assert.Equal(
            new[]
            {
                Vec3.Zero,
                new Vec3(60, 0, 0),
                new Vec3(40, 0, 0),
                new Vec3(0, 50, 0),
                new Vec3(40, 50, 0),
                new Vec3(0, 0, 20),
                new Vec3(40, 0, 20),
                new Vec3(0, 50, 20),
                new Vec3(40, 50, 20),
            },
            candidates);
        Assert.Equal(candidates.Count, candidates.Distinct().Count());
    }

    [Fact]
    public void ExtremePointCandidateGenerator_UsesAllowedOverhangWallAnchorsInSortedOrder()
    {
        var generator = new ExtremePointCandidateGenerator();
        var pallet = TestHelpers.Pallet("p1", 100, 80, 100);

        var candidates = new List<Vec3>();
        generator.Generate(
            pallet,
            new Size3(60, 30, 20),
            overhangToleranceMm: 10,
            new[] { Vec3.Zero },
            new HashSet<Vec3> { Vec3.Zero },
            new[] { 0 },
            candidates);

        Assert.Equal(16, candidates.Count);
        Assert.Equal(
            new[]
            {
                new Vec3(-10, -10, 0),
                new Vec3(0, -10, 0),
                new Vec3(40, -10, 0),
                new Vec3(50, -10, 0),
            },
            candidates.Skip(1).Take(4));
        Assert.Equal(candidates.Count, candidates.Distinct().Count());
    }

    [Fact]
    public void ExtremePointCandidateGenerator_AppendsToReusableDestination()
    {
        var generator = new ExtremePointCandidateGenerator();
        var existingOrigin = new Vec3(7, 8, 9);
        var candidates = new List<Vec3> { existingOrigin };

        generator.Generate(
            TestHelpers.Pallet("p1", 100, 80, 100),
            new Size3(60, 30, 20),
            overhangToleranceMm: 0,
            new[] { Vec3.Zero },
            new HashSet<Vec3> { Vec3.Zero },
            new[] { 0 },
            candidates);

        Assert.Equal(existingOrigin, candidates[0]);
        Assert.Equal(5, candidates.Count);
    }

    [Fact]
    public void ExtremePointCandidateGenerator_BoxAware_AddsTopCornerAnchorsAfterRegularCandidates()
    {
        var generator = new ExtremePointCandidateGenerator();
        var pallet = TestHelpers.Pallet("p1", 100, 80, 100);
        var itemSize = new Size3(20, 10, 5);
        var extremePoints = new[] { Vec3.Zero };
        var extremePointSet = extremePoints.ToHashSet();
        var placedBoxes = new[]
        {
            new PlacedBox(new ItemId("i1"), new Box3(0, 0, 0, 40, 20, 10)),
        };

        var regular = new List<Vec3>();
        generator.Generate(pallet, itemSize, 0, extremePoints, extremePointSet, new[] { 10 }, regular);

        var withBoxes = new List<Vec3>();
        generator.Generate(pallet, itemSize, 0, extremePoints, extremePointSet, new[] { 10 }, placedBoxes, withBoxes);

        Assert.Equal(regular, withBoxes.Take(regular.Count));
        Assert.True(withBoxes.Count > regular.Count);
        Assert.Contains(new Vec3(20, 0, 10), withBoxes);
        Assert.Contains(new Vec3(0, 10, 10), withBoxes);
        Assert.Contains(new Vec3(20, 10, 10), withBoxes);
        Assert.Equal(withBoxes.Count, withBoxes.Distinct().Count());
    }

    [Fact]
    public void ExtremePointCandidateGenerator_BoxAware_IgnoresAnchorsOutsidePalletBounds()
    {
        var generator = new ExtremePointCandidateGenerator();
        var pallet = TestHelpers.Pallet("p1", 100, 80, 100);
        var extremePoints = new[] { Vec3.Zero };
        var placedBoxes = new[]
        {
            new PlacedBox(new ItemId("i1"), new Box3(0, 0, 0, 40, 20, 10)),
        };

        var candidates = new List<Vec3>();
        generator.Generate(
            pallet,
            new Size3(60, 30, 20),
            0,
            extremePoints,
            extremePoints.ToHashSet(),
            new[] { 10 },
            placedBoxes,
            candidates);

        Assert.DoesNotContain(candidates, p => p.X < 0 || p.Y < 0 || p.Z < 0);
        Assert.DoesNotContain(candidates, p => p.X > 40 || p.Y > 50);
    }

    [Fact]
    public void GreedyOptimizer_UsesInjectedCandidateGenerator()
    {
        var origin = new Vec3(10, 10, 0);
        var problem = TestHelpers.Problem(
            new[] { TestHelpers.Pallet("p1", 100, 80, 100) },
            new[] { TestHelpers.Type("box", 60, 30, 20) },
            new[] { TestHelpers.Item("i1", "box") });
        var optimizer = new GreedyExtremePointsOptimizer(new FixedCandidateGenerator(origin));

        var solution = optimizer.Optimize(problem, RuleSet.Default);

        Assert.Equal(origin, Assert.Single(solution.Placements).Origin);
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
