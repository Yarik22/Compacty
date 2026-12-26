using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class TaggedStackingTests
{
    [Fact]
    public void ColumnOrdering_PlacesNeutralBetweenConflicts_AndFoodOnlyAtTop()
    {
        var bricks = new List<SurfaceColumnPlanner.ColumnBrick>
        {
            Brick("water-1", chunk: 0, conflicts: true),
            Brick("water-2", chunk: 0, conflicts: true),
            Brick("cola-1", chunk: 0, conflicts: false),
            Brick("food-1", chunk: 1, blocksAbove: true),
        };

        var highOrder = new[] { 3, 0, 1, 2 };
        Assert.True(SurfaceColumnPlanner.TryOrderColumn(highOrder, bricks, out var ordered));
        Assert.Equal(4, ordered.Count);
        Assert.Equal(3, ordered[^1]);
        for (var i = 1; i < ordered.Count; i++)
        {
            Assert.True(bricks[ordered[i - 1]].ChunkIndex <= bricks[ordered[i]].ChunkIndex);
            Assert.False(bricks[ordered[i - 1]].BlocksAbove);
            Assert.False(
                bricks[ordered[i - 1]].ConflictsWithPeers && bricks[ordered[i]].ConflictsWithPeers);
        }

        // Two food bricks cannot share a column because the lower one would carry the upper one.
        var twoFood = new List<SurfaceColumnPlanner.ColumnBrick>
        {
            Brick("food-1", chunk: 0, blocksAbove: true),
            Brick("food-2", chunk: 0, blocksAbove: true),
            Brick("water-1", chunk: 0, conflicts: true),
        };
        Assert.False(SurfaceColumnPlanner.TryOrderColumn(new[] { 0, 1, 2 }, twoFood, out _));

        // A food brick from an earlier chunk cannot sit above a later-chunk brick.
        var lateNeutral = new List<SurfaceColumnPlanner.ColumnBrick>
        {
            Brick("food-1", chunk: 0, blocksAbove: true),
            Brick("cola-1", chunk: 1, conflicts: false),
        };
        Assert.False(SurfaceColumnPlanner.TryOrderColumn(new[] { 0, 1 }, lateNeutral, out _));
    }

    [Fact]
    public void SurfaceAwareOptimizer_HonoursWaterAndFoodStackingTags()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 1200, 800, 1800) };
        var types = new[]
        {
            TestHelpers.Type("water", 300, 200, 330, tags: new[] { "water" }),
            TestHelpers.Type("sparkling", 300, 200, 330, tags: new[] { "water" }),
            TestHelpers.Type("cola", 300, 200, 330),
            TestHelpers.Type("bundle", 600, 400, 200),
            TestHelpers.Type("mineral", 300, 200, 220, tags: new[] { "water" }),
            TestHelpers.Type("small", 300, 200, 150),
            TestHelpers.Type("food", 400, 300, 180, tags: new[] { "food", "fragile" }),
        };
        var items = new List<Item>();
        items.AddRange(TestHelpers.ItemsOfType("water", 4, "water"));
        items.AddRange(TestHelpers.ItemsOfType("sparkling", 2, "sparkling"));
        items.AddRange(TestHelpers.ItemsOfType("cola", 3, "cola"));
        items.AddRange(TestHelpers.ItemsOfType("bundle", 2, "bundle"));
        items.AddRange(TestHelpers.ItemsOfType("mineral", 2, "mineral"));
        items.AddRange(TestHelpers.ItemsOfType("small", 2, "small"));
        items.AddRange(TestHelpers.ItemsOfType("food", 2, "food"));
        // 4*19.8 + 2*19.8 + 3*19.8 = 178.2 L > 150 L, so food ends up in a later chunk.
        var settings = TestHelpers.DefaultSettings(maxChunkVolume: 150_000_000);
        var request = TestHelpers.Request(types, items, settings: settings, pallets: pallets);

        var result = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(items.Count, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        TestHelpers.AssertValid(result, request);
        Assert.All(
            result.FinalLayout!.AllPlacements,
            p => Assert.Contains(p.Orientation, new[] { Orientation.WDH, Orientation.DWH }));
        Assert.Equal(
            items.Select(i => i.Id),
            TestHelpers.PickedItemIds(result));
        // The food boxes carry the food tag and must never have another box resting on them.
        var foodIds = items.Where(i => i.TypeId == new ItemTypeId("food")).Select(i => i.Id).ToHashSet();
        var placements = result.FinalLayout!.AllPlacements;
        foreach (var food in placements.Where(p => foodIds.Contains(p.ItemId)))
        {
            var foodSize = new Size3(400, 300, 180);
            var box = Compacty.Palletization.Geometry.OrientationGeometry.Place(foodSize, food.Orientation, food.Origin);
            Assert.DoesNotContain(
                placements,
                other =>
                {
                    if (other.ItemId == food.ItemId)
                    {
                        return false;
                    }

                    var otherSize = types.Single(t => t.Id == new ItemTypeId(other.ItemId.Value.Split('-')[0])).Size;
                    var otherBox = Compacty.Palletization.Geometry.OrientationGeometry.Place(
                        otherSize,
                        other.Orientation,
                        other.Origin);
                    return otherBox.Min.Z == box.Max.Z &&
                           otherBox.Min.X < box.Max.X && box.Min.X < otherBox.Max.X &&
                           otherBox.Min.Y < box.Max.Y && box.Min.Y < otherBox.Max.Y;
                });
        }
    }

    private static SurfaceColumnPlanner.ColumnBrick Brick(
        string itemId,
        int chunk,
        bool blocksAbove = false,
        bool conflicts = false)
    {
        var sub = new SurfaceColumnPlanner.SubBox(
            new ItemId(itemId),
            Orientation.WDH,
            0,
            0,
            300,
            200);
        return new SurfaceColumnPlanner.ColumnBrick(
            300,
            200,
            330,
            new[] { sub },
            CanRotate: true,
            ChunkIndex: chunk,
            BlocksAbove: blocksAbove,
            ConflictsWithPeers: conflicts);
    }
}
