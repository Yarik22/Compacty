namespace Compacty.Palletization.Tests;

public class AnalysisTests
{
    private static PalletizationProblem MakeProblem(
        PalletSpec[] pallets,
        PalletizationSettings? settings,
        params (string Id, int Width, int Depth, int Height)[] items)
    {
        var types = new List<ItemType>();
        var instances = new List<Item>();
        foreach (var (id, width, depth, height) in items)
        {
            var typeId = "type-" + id;
            types.Add(TestHelpers.Type(typeId, width, depth, height));
            instances.Add(TestHelpers.Item(id, typeId));
        }

        return TestHelpers.Problem(pallets, types, instances, settings);
    }

    private static FinalLayout Layout(PalletSpec pallet, params Placement[] placements) =>
        new(new[] { new PalletLayout(pallet, placements) }, Array.Empty<ItemId>());

    [Fact]
    public void SingleBox_AtCorner_HasManualFreeSpacePerimeterAndTop()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var problem = MakeProblem(new[] { pallet }, null, ("i1", 600, 400, 500));
        var layout = Layout(pallet, TestHelpers.Place("i1", "p", 0, 0, 0));

        var metrics = new LayoutAnalyzer().Analyze(layout, problem).ForPallet(new PalletId("p"));

        Assert.Equal(1, metrics.ItemCount);
        Assert.Equal(120_000_000L, metrics.OccupiedVolumeMm3);
        Assert.Equal(120_000_000L, metrics.BoundingVolumeMm3);
        Assert.Equal(Ratio.Zero, metrics.FreeSpace);
        Assert.Equal(Ratio.Create(5, 72), metrics.Occupancy);

        var perimeter = metrics.Perimeter!;
        Assert.Equal(Ratio.Create(1, 2), perimeter.NegativeX);
        Assert.Equal(Ratio.Create(3, 4), perimeter.PositiveX);
        Assert.Equal(Ratio.Create(1, 2), perimeter.NegativeY);
        Assert.Equal(Ratio.Create(3, 4), perimeter.PositiveY);
        Assert.Equal(Ratio.Create(3, 4), perimeter.Worst);
        Assert.Equal(Ratio.Create(5, 8), perimeter.Average);
        Assert.Equal(Ratio.Create(1, 2), perimeter[PalletSide.NegativeX]);

        var top = metrics.TopSurface!;
        Assert.Equal(Ratio.Zero, top.Deviation);
        Assert.Equal(0, top.MaxDropMm);
        Assert.Equal(500, top.TopHeightMm);
        Assert.Equal(240_000L, top.FootprintAreaMm2);
    }

    [Fact]
    public void FreeSpace_IsHoleShareInsideBoundingBox()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var problem = MakeProblem(
            new[] { pallet },
            null,
            ("i1", 100, 100, 100),
            ("i2", 100, 100, 100));
        var layout = Layout(
            pallet,
            TestHelpers.Place("i1", "p", 0, 0, 0),
            TestHelpers.Place("i2", "p", 200, 0, 0));

        var metrics = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0];

        Assert.Equal(2_000_000L, metrics.OccupiedVolumeMm3);
        Assert.Equal(3_000_000L, metrics.BoundingVolumeMm3);
        Assert.Equal(Ratio.Create(1, 3), metrics.FreeSpace);
        Assert.Equal(Ratio.Create(2_000_000, 1_728_000_000), metrics.Occupancy);
    }

    [Fact]
    public void TopSurface_UsesHighestStackPointAndFootprintArea()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { pallet },
            null,
            ("i1", 500, 1000, 1000),
            ("i2", 500, 1000, 500));
        var layout = Layout(
            pallet,
            TestHelpers.Place("i1", "p", 0, 0, 0),
            TestHelpers.Place("i2", "p", 500, 0, 0));

        var metrics = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0];
        var top = metrics.TopSurface!;
        Assert.Equal(Ratio.Create(1, 2), top.Deviation);
        Assert.Equal(500, top.MaxDropMm);
        Assert.Equal(1000, top.TopHeightMm);
        Assert.Equal(1_000_000L, top.FootprintAreaMm2);
        Assert.Equal(0, top.EpsilonMm);

        var settings200 = TestHelpers.DefaultSettings(topEpsilonMm: 500);
        var metricsWithTolerance = new LayoutAnalyzer()
            .Analyze(layout, MakeProblem(new[] { pallet }, settings200, ("i1", 500, 1000, 1000), ("i2", 500, 1000, 500)))
            .Pallets[0];
        Assert.Equal(Ratio.Zero, metricsWithTolerance.TopSurface!.Deviation);
        Assert.Equal(500, metricsWithTolerance.TopSurface!.MaxDropMm);
    }

    [Fact]
    public void TopSurface_IndependentNotch_CountsOnlyShadowedFootprint()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { pallet },
            TestHelpers.DefaultSettings(topEpsilonMm: 0),
            ("i1", 500, 500, 300),
            ("i2", 500, 500, 300),
            ("i3", 100, 100, 100));
        var layout = Layout(
            pallet,
            TestHelpers.Place("i1", "p", 0, 0, 0),
            TestHelpers.Place("i2", "p", 0, 0, 300),
            TestHelpers.Place("i3", "p", 600, 600, 0));

        var top = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0].TopSurface!;

        Assert.Equal(260_000L, top.FootprintAreaMm2);
        Assert.Equal(600, top.TopHeightMm);
        Assert.Equal(500, top.MaxDropMm);
        Assert.Equal(Ratio.Create(10_000, 260_000), top.Deviation);
    }

    [Fact]
    public void TopSurface_DropEqualToEpsilon_IsNotADefect()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var settings = TestHelpers.DefaultSettings(topEpsilonMm: 500);
        var problem = MakeProblem(
            new[] { pallet },
            settings,
            ("i1", 500, 500, 300),
            ("i2", 500, 500, 300),
            ("i3", 100, 100, 100));
        var layout = Layout(
            pallet,
            TestHelpers.Place("i1", "p", 0, 0, 0),
            TestHelpers.Place("i2", "p", 0, 0, 300),
            TestHelpers.Place("i3", "p", 600, 600, 0));

        var top = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0].TopSurface!;
        Assert.Equal(Ratio.Zero, top.Deviation);
        Assert.Equal(500, top.MaxDropMm);
    }

    [Fact]
    public void Perimeter_OverhangIsCountedByAbsoluteValue()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, null, ("i1", 1100, 1000, 100));
        var layout = Layout(pallet, TestHelpers.Place("i1", "p", -50, 0, 0));

        var perimeter = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0].Perimeter!;

        // 50 mm overhang on both X sides over the 100 mm stack height, normalized by W * D * zMax.
        Assert.Equal(Ratio.Create(1, 20), perimeter.NegativeX);
        Assert.Equal(Ratio.Create(1, 20), perimeter.PositiveX);
        Assert.Equal(Ratio.Zero, perimeter.NegativeY);
        Assert.Equal(Ratio.Zero, perimeter.PositiveY);
        Assert.Equal(Ratio.Create(1, 20), perimeter.Worst);
    }

    [Fact]
    public void Perimeter_FullBlock_IsZeroOnAllSides()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { pallet },
            null,
            ("i1", 500, 1000, 500),
            ("i2", 500, 1000, 500));
        var layout = Layout(
            pallet,
            TestHelpers.Place("i1", "p", 0, 0, 0),
            TestHelpers.Place("i2", "p", 500, 0, 0));

        var perimeter = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0].Perimeter!;
        Assert.Equal(Ratio.Zero, perimeter.Worst);
        Assert.Equal(Ratio.Zero, perimeter.Average);
    }

    [Fact]
    public void BoundingBox_IncludesAllowedOverhang()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, null, ("i1", 1200, 1000, 100));
        var layout = Layout(pallet, TestHelpers.Place("i1", "p", -100, 0, 0));

        var metrics = new LayoutAnalyzer().Analyze(layout, problem).Pallets[0];
        Assert.Equal(120_000_000L, metrics.BoundingVolumeMm3);
        Assert.Equal(Ratio.Zero, metrics.FreeSpace);
        Assert.Equal(Ratio.Create(3, 25), metrics.Occupancy);
    }

    [Fact]
    public void Aggregate_ExcludesEmptyPallets_AndComputesImbalanceAndFreeSpace()
    {
        var p1 = TestHelpers.Pallet("p1", 1000, 1000, 1000);
        var p2 = TestHelpers.Pallet("p2", 1000, 1000, 1000);
        var p3 = TestHelpers.Pallet("p3", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { p1, p2, p3 },
            null,
            ("a1", 100, 100, 100),
            ("a2", 100, 100, 100),
            ("b", 500, 500, 500));
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(p1, new[] { TestHelpers.Place("a1", "p1", 0, 0, 0), TestHelpers.Place("a2", "p1", 200, 0, 0) }),
                new PalletLayout(p2, new[] { TestHelpers.Place("b", "p2", 0, 0, 0) }),
                new PalletLayout(p3, Array.Empty<Placement>()),
            },
            Array.Empty<ItemId>());

        var measurements = new LayoutAnalyzer().Analyze(layout, problem);
        var m1 = measurements.ForPallet(new PalletId("p1"));
        var m2 = measurements.ForPallet(new PalletId("p2"));
        var m3 = measurements.ForPallet(new PalletId("p3"));

        Assert.Equal(Ratio.Create(1, 3), m1.FreeSpace);
        Assert.Equal(Ratio.Create(1, 500), m1.Occupancy);
        Assert.Equal(Ratio.Zero, m2.FreeSpace);
        Assert.Equal(Ratio.Create(1, 8), m2.Occupancy);

        Assert.True(m3.IsEmpty);
        Assert.Equal(0, m3.ItemCount);
        Assert.Equal(Ratio.Zero, m3.Occupancy);
        Assert.Null(m3.FreeSpace);
        Assert.Null(m3.Perimeter);
        Assert.Null(m3.TopSurface);

        var aggregate = measurements.Aggregate;
        Assert.Equal(2, aggregate.UsedPalletCount);
        // Worst side is +Y on P1: covered cells Y=100 over X[0,100] and [200,300] (9e6 each),
        // uncovered cells over X[100,200] and [300,1000] at full depth (10e6 + 70e6) -> 98e6 / 100e6.
        Assert.Equal(Ratio.Create(49, 50), aggregate.WorstPerimeter);
        Assert.Equal(Ratio.Zero, aggregate.WorstTopDeviation);
        Assert.Equal(Ratio.Create(1, 3), aggregate.WorstFreeSpace);
        Assert.Equal(Ratio.Create(1, 128), aggregate.TotalFreeSpace);
        Assert.Equal(aggregate.TotalFreeSpace, aggregate.WeightedFreeSpace);
        Assert.Equal(Ratio.Create(123, 1000), aggregate.Imbalance);
        Assert.Equal(Ratio.Create(1, 500), aggregate.MinOccupancy);
        Assert.Equal(Ratio.Create(1, 8), aggregate.MaxOccupancy);
    }

    [Fact]
    public void AllEmptyPallets_HaveNoAggregates()
    {
        var p1 = TestHelpers.Pallet("p1", 1000, 1000, 1000);
        var p2 = TestHelpers.Pallet("p2", 500, 500, 500);
        var problem = MakeProblem(new[] { p1, p2 }, null, ("i1", 100, 100, 100));
        var layout = new FinalLayout(
            new[] { new PalletLayout(p1, Array.Empty<Placement>()), new PalletLayout(p2, Array.Empty<Placement>()) },
            new[] { new ItemId("i1") });

        var measurements = new LayoutAnalyzer().Analyze(layout, problem);
        Assert.Equal(2, measurements.Pallets.Count);
        Assert.All(measurements.Pallets, m => Assert.True(m.IsEmpty));
        var aggregate = measurements.Aggregate;
        Assert.Equal(0, aggregate.UsedPalletCount);
        Assert.Null(aggregate.WorstPerimeter);
        Assert.Null(aggregate.WorstTopDeviation);
        Assert.Null(aggregate.WorstFreeSpace);
        Assert.Null(aggregate.TotalFreeSpace);
        Assert.Null(aggregate.WeightedFreeSpace);
        Assert.Null(aggregate.Imbalance);
        Assert.Null(aggregate.MinOccupancy);
        Assert.Null(aggregate.MaxOccupancy);
    }
}
