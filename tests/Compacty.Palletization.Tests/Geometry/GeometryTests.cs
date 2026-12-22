namespace Compacty.Palletization.Tests;

public class GeometryTests
{
    private static Box3 Box(int x, int y, int z, int sx, int sy, int sz) =>
        new(x, y, z, x + sx, y + sy, z + sz);

    [Fact]
    public void Overlaps_RequiresPositiveVolume_OnAllAxes()
    {
        var a = Box(0, 0, 0, 100, 100, 100);

        Assert.True(BoxGeometry.Overlaps(a, Box(99, 0, 0, 100, 100, 100)));
        Assert.True(BoxGeometry.Overlaps(a, Box(0, 99, 0, 100, 100, 100)));
        Assert.True(BoxGeometry.Overlaps(a, Box(0, 0, 99, 100, 100, 100)));
        Assert.True(BoxGeometry.Overlaps(Box(10, 20, 30, 10, 10, 10), Box(15, 25, 35, 1, 1, 1)));

        // Touching faces, edges and corners are allowed.
        Assert.False(BoxGeometry.Overlaps(a, Box(100, 0, 0, 100, 100, 100)));
        Assert.False(BoxGeometry.Overlaps(a, Box(0, 100, 0, 100, 100, 100)));
        Assert.False(BoxGeometry.Overlaps(a, Box(0, 0, 100, 100, 100, 100)));
        Assert.False(BoxGeometry.Overlaps(a, Box(100, 100, 100, 100, 100, 100)));
        Assert.False(BoxGeometry.Overlaps(a, Box(200, 0, 0, 100, 100, 100)));

        Assert.Equal(BoxGeometry.Overlaps(a, Box(50, 50, 50, 100, 100, 100)), BoxGeometry.Overlaps(Box(50, 50, 50, 100, 100, 100), a));
    }

    [Fact]
    public void IntersectionVolume_And_Contains_AreExact()
    {
        var a = Box(0, 0, 0, 100, 100, 100);
        var b = Box(50, 50, 50, 100, 100, 100);
        Assert.Equal(125_000L, BoxGeometry.IntersectionVolume(a, b));
        Assert.Equal(0L, BoxGeometry.IntersectionVolume(a, Box(100, 0, 0, 10, 10, 10)));

        Assert.True(BoxGeometry.Contains(a, Box(0, 0, 0, 100, 100, 100)));
        Assert.True(BoxGeometry.Contains(a, Box(10, 10, 10, 10, 10, 10)));
        Assert.False(BoxGeometry.Contains(a, Box(50, 50, 50, 100, 100, 100)));
    }

    [Fact]
    public void HorizontalOverhang_And_ToleranceBoundary()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 800, 1000);

        Assert.Equal(new OverhangMeasure(0, 0, 0, 0), BoxGeometry.HorizontalOverhang(Box(0, 0, 0, 1000, 800, 100), pallet));
        Assert.Equal(new OverhangMeasure(50, 50, 0, 0), BoxGeometry.HorizontalOverhang(Box(-50, 0, 0, 1100, 800, 100), pallet));
        Assert.Equal(new OverhangMeasure(0, 1, 2, 0), BoxGeometry.HorizontalOverhang(Box(0, -2, 0, 1001, 800, 100), pallet));

        var overhanging = Box(-50, 0, 0, 1100, 800, 100);
        Assert.False(BoxGeometry.ExceedsPalletBounds(overhanging, pallet, 50));
        Assert.True(BoxGeometry.ExceedsPalletBounds(overhanging, pallet, 49));
        Assert.Equal(50, BoxGeometry.HorizontalOverhang(overhanging, pallet).Max);
    }

    [Fact]
    public void HeightExcess_And_ToleranceBoundary()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 800, 1000);
        var box = Box(0, 0, 0, 100, 100, 1100);
        Assert.Equal(100, BoxGeometry.HeightExcess(box, pallet));
        Assert.False(BoxGeometry.ExceedsHeight(box, pallet, 100));
        Assert.True(BoxGeometry.ExceedsHeight(box, pallet, 99));
        Assert.True(BoxGeometry.ExceedsHeight(box, pallet, 0));
        Assert.Equal(0, BoxGeometry.HeightExcess(Box(0, 0, 0, 100, 100, 1000), pallet));
    }

    [Fact]
    public void SupportArea_OnPalletBase_ClipsToPalletAndDoesNotCountOverhang()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 800, 1000);

        Assert.Equal(500_000L, SupportGeometry.SupportArea(Box(0, 0, 0, 1000, 500, 100), pallet, Array.Empty<Box3>()));
        Assert.Equal(500_000L, SupportGeometry.SupportArea(Box(0, 0, 0, 1000, 500, 100), pallet, new[] { Box(0, 0, 100, 1000, 800, 50) }));

        // Base x in [-100, 500): only x in [0, 500) is supported by the pallet.
        Assert.Equal(500L * 800, SupportGeometry.SupportArea(Box(-100, 0, 0, 600, 800, 100), pallet, Array.Empty<Box3>()));
        Assert.Equal(Ratio.Create(5, 6), SupportGeometry.SupportRatio(Box(-100, 0, 0, 600, 800, 100), pallet, Array.Empty<Box3>()));

        // Base hanging beyond the pallet in +X and +Y.
        Assert.Equal(0L, SupportGeometry.SupportArea(Box(1000, 800, 0, 100, 100, 100), pallet, Array.Empty<Box3>()));
    }

    [Fact]
    public void SupportArea_OnBoxes_UnionsRectanglesAtExactHeight()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var baseBox = Box(0, 0, 100, 200, 200, 100);

        // Two top faces overlapping each other: union must not double-count.
        var supports = new[]
        {
            Box(0, 0, 0, 200, 100, 100),
            Box(0, 0, 0, 200, 200, 100),
        };
        Assert.Equal(40_000L, SupportGeometry.SupportArea(baseBox, pallet, supports));

        // Faces at a different height or side contact are not support.
        var wrongHeight = new[] { Box(0, 0, 0, 200, 200, 99) };
        Assert.Equal(0L, SupportGeometry.SupportArea(baseBox, pallet, wrongHeight));
        var sideContact = new[] { Box(200, 0, 0, 50, 200, 100) };
        Assert.Equal(0L, SupportGeometry.SupportArea(baseBox, pallet, sideContact));

        var half = new[] { Box(0, 0, 0, 100, 200, 100) };
        Assert.Equal(Ratio.Create(1, 2), SupportGeometry.SupportRatio(baseBox, pallet, half));
    }

    [Fact]
    public void HeightField_ReportsCellHeightsAndExtremes()
    {
        var empty = HeightField.Build(Array.Empty<Box3>());
        Assert.True(empty.IsEmpty);
        Assert.Equal(0, empty.MaxHeight());

        var boxes = new[]
        {
            Box(0, 0, 0, 100, 100, 300),
            Box(100, 0, 0, 100, 100, 200),
            Box(0, 100, 0, 100, 100, 100),
        };
        var field = HeightField.Build(boxes);
        Assert.Equal(2, field.CellCountX);
        Assert.Equal(2, field.CellCountY);
        Assert.Equal(300, field.MaxHeight());
        Assert.Equal(100, field.MinCoveredHeight());
        Assert.Equal(300, field.GetHeight(0, 0));
        Assert.Equal(200, field.GetHeight(1, 0));
        Assert.Equal(100, field.GetHeight(0, 1));
        Assert.Equal(0, field.GetHeight(1, 1));
    }
}
