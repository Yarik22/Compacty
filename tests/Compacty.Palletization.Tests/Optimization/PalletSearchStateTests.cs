using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class PalletSearchStateTests
{
    [Fact]
    public void Clone_CopiesMutableCollectionsAndAllowsIndependentPlacement()
    {
        var state = new PalletSearchState(TestHelpers.Pallet("p1", 100, 80, 100), 0, 0);
        state.Add(new PlacedBox(
            new ItemId("i1"),
            Box3.FromOriginSize(Vec3.Zero, new Size3(20, 20, 20))));

        var branch = state.Clone();
        branch.Add(new PlacedBox(
            new ItemId("i2"),
            Box3.FromOriginSize(new Vec3(20, 0, 0), new Size3(10, 10, 20))));
        branch.Add(new PlacedBox(
            new ItemId("i3"),
            Box3.FromOriginSize(new Vec3(30, 0, 0), new Size3(10, 10, 10))));

        Assert.Single(state.Boxes);
        Assert.Equal(8_000, state.OccupiedVolume);
        Assert.Equal(4, state.ExtremePoints.Count);
        Assert.Single(state.BoxesByTop[20]);

        Assert.Equal(3, branch.Boxes.Count);
        Assert.Equal(11_000, branch.OccupiedVolume);
        Assert.Equal(10, branch.ExtremePoints.Count);
        Assert.Equal(2, branch.BoxesByTop[20].Count);
        Assert.Single(branch.BoxesByTop[10]);
        Assert.Contains(10, branch.ZLevels);
        Assert.Contains(20, branch.ZLevels);
    }
}
