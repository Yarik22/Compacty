using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class SurfaceChunkRepairTests
{
    [Fact]
    public void InvertedLayers_AreSwappedBottomUp_KeepingTheSameTopSurface()
    {
        var pallet = TestHelpers.Pallet("p1", 1200, 800, 1000);
        var types = new[]
        {
            TestHelpers.Type("small", 300, 200, 150),
            TestHelpers.Type("big", 600, 400, 180),
        };
        var items = new[]
        {
            TestHelpers.Item("s1", "small"),
            TestHelpers.Item("s2", "small"),
            TestHelpers.Item("s3", "small"),
            TestHelpers.Item("s4", "small"),
            TestHelpers.Item("b1", "big"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var chunkIndices = new[] { 0, 0, 0, 0, 1 };
        var placements = new[]
        {
            TestHelpers.Place("b1", "p1", 0, 0, 0),
            TestHelpers.Place("s1", "p1", 0, 0, 180),
            TestHelpers.Place("s2", "p1", 300, 0, 180),
            TestHelpers.Place("s3", "p1", 0, 200, 180),
            TestHelpers.Place("s4", "p1", 300, 200, 180),
        };

        var repaired = SurfaceChunkRepair.TryRepair(problem, placements, chunkIndices);

        Assert.NotNull(repaired);
        Assert.Equal(5, repaired!.Count);
        var big = repaired.Single(p => p.ItemId == new ItemId("b1"));
        Assert.Equal(150, big.Origin.Z);
        Assert.All(
            repaired.Where(p => p.ItemId != new ItemId("b1")),
            p => Assert.Equal(0, p.Origin.Z));
        Assert.Equal(330, big.Origin.Z + problem.Catalog.GetSize(big.ItemId).Height);
        var topHeights = repaired
            .Select(p =>
            {
                var size = problem.Catalog.GetSize(p.ItemId);
                var box = Compacty.Palletization.Geometry.OrientationGeometry.Place(
                    size,
                    p.Orientation,
                    p.Origin);
                return box.MaxZ;
            })
            .ToArray();
        Assert.Equal(330, topHeights.Max());
        Assert.Equal(150, topHeights.Where(h => h < 330).Distinct().Single());
    }
}
