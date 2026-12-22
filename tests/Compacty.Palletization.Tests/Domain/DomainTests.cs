namespace Compacty.Palletization.Tests;

public class DomainTests
{
    [Fact]
    public void Ratio_Normalizes_And_ComparesExactly()
    {
        var half = Ratio.Create(2, 4);
        Assert.Equal(1, half.Numerator);
        Assert.Equal(2, half.Denominator);
        Assert.Equal(Ratio.Create(1, 2), half);
        Assert.Equal(Ratio.Zero, Ratio.Create(0, 17));
        Assert.Equal(Ratio.One, Ratio.FromWhole(1));

        Assert.True(Ratio.Create(1, 3) < half);
        Assert.True(Ratio.Create(2, 3) > half);
        Assert.True(Ratio.Create(long.MaxValue - 1, long.MaxValue) < Ratio.One);
        Assert.Equal(Ratio.One, Ratio.Create(long.MaxValue, long.MaxValue));
    }

    [Fact]
    public void Ratio_Arithmetic_IsExact()
    {
        Assert.Equal(Ratio.Create(1, 2), Ratio.Create(1, 3) + Ratio.Create(1, 6));
        Assert.Equal(Ratio.Create(1, 6), Ratio.Create(1, 2) - Ratio.Create(1, 3));
        Assert.Equal(Ratio.Create(2, 1), Ratio.Create(2, 3) * 3);
        Assert.Equal(Ratio.Create(1, 3), Ratio.Create(2, 3) / 2);
        Assert.Equal(Ratio.Create(1, 2), Ratio.Min(Ratio.Create(1, 2), Ratio.Create(2, 3)));
        Assert.Equal(Ratio.Create(2, 3), Ratio.Max(Ratio.Create(1, 2), Ratio.Create(2, 3)));
        Assert.Equal(0.5, Ratio.Create(1, 2).ToDouble(), 12);
        Assert.Equal("1/2", Ratio.Create(1, 2).ToString());
    }

    [Fact]
    public void Ratio_Rejects_InvalidOperands()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Ratio.Create(-1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ratio.Create(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ratio.Create(1, -2));
        Assert.Throws<InvalidOperationException>(() => Ratio.Create(1, 2) - Ratio.Create(2, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ratio.One * -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => Ratio.One / 0);
    }

    [Fact]
    public void Size3_RequiresPositiveDimensions()
    {
        var size = new Size3(1200, 800, 1800);
        Assert.Equal(1_728_000_000L, size.Volume);
        Assert.Equal(960_000L, size.BaseArea);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Size3(0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Size3(1, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Size3(1, 1, 0));
    }

    [Fact]
    public void OrientationGeometry_ProducesAllSixPermutations()
    {
        var size = new Size3(10, 20, 30);
        var expected = new Dictionary<Orientation, Size3>
        {
            [Orientation.WDH] = new(10, 20, 30),
            [Orientation.DWH] = new(20, 10, 30),
            [Orientation.WHD] = new(10, 30, 20),
            [Orientation.HWD] = new(30, 10, 20),
            [Orientation.DHW] = new(20, 30, 10),
            [Orientation.HDW] = new(30, 20, 10),
        };

        Assert.Equal(6, Enum.GetValues<Orientation>().Length);
        foreach (var (orientation, oriented) in expected)
        {
            Assert.Equal(oriented, OrientationGeometry.Apply(orientation, size));
            Assert.Equal(size.Volume, oriented.Volume);
        }

        Assert.Equal(6, expected.Values.Distinct().Count());
        Assert.Throws<ArgumentOutOfRangeException>(() => OrientationGeometry.Apply((Orientation)99, size));
    }

    [Fact]
    public void DistinctAllowed_DeduplicatesIdenticalDimensions()
    {
        var squareBase = new Size3(100, 100, 200);
        var distinct = OrientationGeometry.DistinctAllowed(squareBase, OrientationSet.All);
        Assert.Equal(3, distinct.Count);
        Assert.Equal(
            new[] { Orientation.WDH, Orientation.WHD, Orientation.HWD },
            distinct.Select(d => d.Orientation).ToArray());

        var cube = new Size3(50, 50, 50);
        var cubeOrientations = OrientationGeometry.DistinctAllowed(cube, OrientationSet.All);
        Assert.Single(cubeOrientations);
        Assert.Equal(Orientation.WDH, cubeOrientations[0].Orientation);

        var upright = OrientationGeometry.DistinctAllowed(new Size3(10, 20, 30), OrientationSet.Upright);
        Assert.Equal(new[] { Orientation.WDH, Orientation.DWH }, upright.Select(d => d.Orientation).ToArray());
    }

    [Fact]
    public void OrientationSet_IsNonEmpty_AndNormalized()
    {
        var set = OrientationSet.From(Orientation.DWH, Orientation.WDH, Orientation.DWH);
        Assert.Equal(2, set.Count);
        Assert.Equal(new[] { Orientation.WDH, Orientation.DWH }, set.Items);
        Assert.True(set.Contains(Orientation.WDH));
        Assert.False(set.Contains(Orientation.WHD));
        Assert.Throws<ArgumentException>(() => OrientationSet.From());
        Assert.True(default(OrientationSet).IsEmpty);
    }

    [Fact]
    public void ItemType_And_Item_ExposeTagsAndOverride()
    {
        var type = TestHelpers.Type("type", 100, 200, 300, tags: new[] { "needs-pad" });
        Assert.True(type.HasTag("needs-pad"));
        Assert.False(type.HasTag("other"));
        Assert.Equal(OrientationSet.All, type.AllowedOrientations);

        var overridden = TestHelpers.Item("i1", "type", OrientationSet.Upright);
        Assert.Equal(OrientationSet.Upright, overridden.AllowedOrientationsOverride);
        Assert.Throws<ArgumentException>(() => new Item(new ItemId("i2"), new ItemTypeId("type"), OrientationSet.From()));
        Assert.Throws<ArgumentException>(() => new Item(new ItemId(" "), new ItemTypeId("type")));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestHelpers.Type("bad", 0, 1, 1));
    }

    [Fact]
    public void PalletSpec_Default_IsEuroPallet()
    {
        var pallet = PalletSpec.Default();
        Assert.Equal(new PalletId("pallet-1"), pallet.Id);
        Assert.Equal(1200, pallet.Width);
        Assert.Equal(800, pallet.Depth);
        Assert.Equal(1800, pallet.MaxHeight);
        Assert.Equal(1_728_000_000L, pallet.PalletVolume);

        var custom = PalletSpec.Default(new PalletId("p2"));
        Assert.Equal(new PalletId("p2"), custom.Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => TestHelpers.Pallet("p", 0, 800, 1800));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestHelpers.Pallet("p", 1200, 800, 0));
        Assert.Throws<ArgumentException>(() => TestHelpers.Pallet(" "));
    }

    [Fact]
    public void PalletLayout_And_FinalLayout_EnforceUniqueness()
    {
        var pallet1 = TestHelpers.Pallet("p1");
        var pallet2 = TestHelpers.Pallet("p2");
        var placement = TestHelpers.Place("i1", "p1", 0, 0, 0);

        var layout1 = new PalletLayout(pallet1, new[] { placement });
        Assert.Equal(1, layout1.ItemCount);
        Assert.False(layout1.IsEmpty);

        Assert.Throws<ArgumentException>(() => new PalletLayout(pallet1, new[] { placement, placement }));
        Assert.Throws<ArgumentException>(() => new PalletLayout(pallet2, new[] { placement }));

        var empty2 = new PalletLayout(pallet2, Array.Empty<Placement>());
        var final = new FinalLayout(new[] { layout1, empty2 }, new[] { new ItemId("i2") });
        Assert.Equal(2, final.Pallets.Count);
        Assert.Equal(1, final.PlacedCount);
        Assert.True(final.Pallets[1].IsEmpty);
        Assert.True(final.TryFindPlacement(new ItemId("i1"), out var found));
        Assert.Equal(placement, found);
        Assert.False(final.TryFindPlacement(new ItemId("i2"), out _));

        Assert.Throws<ArgumentException>(() => new FinalLayout(new[] { layout1, layout1 }, Array.Empty<ItemId>()));
        Assert.Throws<ArgumentException>(() => new FinalLayout(
            new[] { layout1, new PalletLayout(pallet2, new[] { TestHelpers.Place("i1", "p2", 0, 0, 0) }) },
            Array.Empty<ItemId>()));
        Assert.Throws<ArgumentException>(() => new FinalLayout(new[] { layout1 }, new[] { new ItemId("i1") }));
        Assert.Throws<ArgumentException>(() => new FinalLayout(
            new[] { layout1 },
            new[] { new ItemId("i2"), new ItemId("i2") }));
    }

    [Fact]
    public void Settings_ValidateRanges_And_ComputeEffectiveThreshold()
    {
        Assert.Equal(Ratio.Create(7, 10), new SupportSettings(Ratio.Create(4, 5), Ratio.Create(1, 10)).EffectiveThreshold);
        Assert.Equal(Ratio.Zero, new SupportSettings(Ratio.Create(1, 10), Ratio.Create(1, 4)).EffectiveThreshold);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupportSettings(Ratio.Create(6, 5), Ratio.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupportSettings(Ratio.One, Ratio.Create(6, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundarySettings(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundarySettings(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToleranceGates(Ratio.Create(6, 5), null, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToleranceGates(null, Ratio.Create(6, 5), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToleranceGates(null, null, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkSettings(0));
        Assert.Throws<ArgumentNullException>(() => new PalletizationSettings(null!, new BoundarySettings(0, 0), new ToleranceGates(null, null, 0), new ChunkSettings(1)));
    }

    [Fact]
    public void Catalog_And_Problem_RejectDuplicatesAndUnknownTypes()
    {
        var type = TestHelpers.Type("t1", 100, 100, 100);
        var item = TestHelpers.Item("i1", "t1");

        Assert.Throws<ArgumentException>(() => new ItemCatalog(new[] { type, type }, new[] { item }));
        Assert.Throws<ArgumentException>(() => new ItemCatalog(new[] { type }, new[] { item, item }));
        Assert.Throws<ArgumentException>(() => new ItemCatalog(new[] { type }, new[] { TestHelpers.Item("i2", "missing") }));
        Assert.Throws<ArgumentException>(() => new PalletizationProblem(
            Array.Empty<PalletSpec>(),
            new[] { type },
            new[] { item },
            TestHelpers.DefaultSettings()));
        Assert.Throws<ArgumentException>(() => new PalletizationProblem(
            new[] { TestHelpers.Pallet("p1"), TestHelpers.Pallet("p1") },
            new[] { type },
            new[] { item },
            TestHelpers.DefaultSettings()));

        var catalog = new ItemCatalog(new[] { type }, new[] { TestHelpers.Item("i2", "t1"), item });
        Assert.Equal(new ItemId("i2"), catalog.Items[0].Id);
        Assert.Equal(new Size3(100, 100, 100), catalog.GetSize(new ItemId("i1")));
        Assert.Equal(OrientationSet.All, catalog.GetAllowedOrientations(new ItemId("i1")));

        catalog = new ItemCatalog(new[] { type }, new[] { TestHelpers.Item("i1", "t1", OrientationSet.Upright) });
        Assert.Equal(OrientationSet.Upright, catalog.GetAllowedOrientations(new ItemId("i1")));
        Assert.Throws<KeyNotFoundException>(() => catalog.GetItem(new ItemId("missing")));
    }
}
