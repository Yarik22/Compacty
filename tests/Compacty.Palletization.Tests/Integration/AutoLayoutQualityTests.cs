using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Tests;

/// <summary>Regression tests for the V1 automatic layout quality criteria.</summary>
public sealed class AutoLayoutQualityTests
{
    [Fact]
    public void SingleLayerExactTiling_IsFlatGapFree_AndUsesOnePallet()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1800),
            TestHelpers.Pallet("p2", 1200, 800, 1800),
        };
        var types = new[] { TestHelpers.Type("tile", 300, 200, 150) };
        var items = TestHelpers.ItemsOfType("tile", 16);
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(16, result.Evaluation!.PlacedCount);
        Assert.Equal(1, result.Evaluation.Aggregate.UsedPalletCount);
        TestHelpers.AssertValid(result, request);
        var metrics = ComputeMetrics(result);
        Assert.Equal(0, metrics.MaxDropMm);
        Assert.Equal(0.0, metrics.WorstTopDeviation);
        Assert.Equal(0.0, metrics.LateralGapRatio);
        Assert.Equal(1.0, metrics.Fill, 6);
        Assert.All(
            result.FinalLayout!.AllPlacements,
            p => Assert.Contains(p.Orientation, new[] { Orientation.WDH, Orientation.DWH }));

        var pallet = request.Pallets![0];
        var boxes = result.FinalLayout.AllPlacements.Select(p =>
        {
            var size = request.ItemTypes.Single(t => t.Id == new ItemTypeId("tile")).Size;
            return OrientationGeometry.Place(size, p.Orientation, p.Origin);
        }).ToArray();
        var surface = SurfaceQuality.Evaluate(new[] { pallet }, new[] { boxes });
        Assert.Equal(1.0, surface.Coverage, 6);
        Assert.Equal(1.0, surface.WorstPalletCoverage, 6);
        Assert.Equal(1.0, surface.PerimeterCoverage, 6);
    }

    [Fact]
    public void Chunks_AreAssembledBottomUp_EvenWhenLaterChunkHasLargerBox()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 600, 400, 1000) };
        var types = new[]
        {
            TestHelpers.Type("small", 300, 200, 100),
            TestHelpers.Type("big", 600, 400, 100),
        };
        var items = new[]
        {
            TestHelpers.Item("s1", "small"),
            TestHelpers.Item("s2", "small"),
            TestHelpers.Item("s3", "small"),
            TestHelpers.Item("s4", "small"),
            TestHelpers.Item("b1", "big"),
        };
        // Four small boxes form chunk 1 (24M mm3); the big box forms chunk 2.
        var settings = TestHelpers.DefaultSettings(maxChunkVolume: 25_000_000);
        var request = TestHelpers.Request(types, items, settings: settings, pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(5, result.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(result, request);
        Assert.Equal(
            new[]
            {
                new ItemId("s1"), new ItemId("s2"), new ItemId("s3"), new ItemId("s4"), new ItemId("b1"),
            },
            TestHelpers.PickedItemIds(result).ToArray());
        var big = result.FinalLayout!.AllPlacements.Single(p => p.ItemId == new ItemId("b1"));
        Assert.True(big.Origin.Z > 0, "later-chunk big box must rest on the earlier chunk, not start a tower below it");
    }

    [Fact]
    public void TwoPalletMixedLoad_IsFlatGapFree_AndKeepsInputOrderInPickingPlan()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1800),
            TestHelpers.Pallet("p2", 1200, 800, 1800),
        };
        var types = new[]
        {
            TestHelpers.Type("big", 600, 400, 500),
            TestHelpers.Type("small", 300, 200, 100),
        };
        var items = new List<Item>();
        for (var i = 0; i < 8; i++)
        {
            items.Add(TestHelpers.Item($"s{i + 1}", "small"));
            items.Add(TestHelpers.Item($"b{i + 1}", "big"));
        }

        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(16, result.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(result, request);
        var metrics = ComputeMetrics(result);
        Assert.True(metrics.MaxDropMm <= 150);
        Assert.True(metrics.WorstTopDeviation <= 0.10);
        Assert.True(metrics.LateralGapRatio <= 0.03);
        Assert.True(metrics.Fill >= 0.80);
        Assert.All(
            result.FinalLayout!.AllPlacements,
            p => Assert.Contains(p.Orientation, new[] { Orientation.WDH, Orientation.DWH }));
        Assert.Equal(
            items.Select(item => item.Id).ToArray(),
            TestHelpers.PickedItemIds(result).ToArray());
        Assert.Equal(
            Enumerable.Range(0, items.Count).ToArray(),
            result.PickingPlan!.Chunks
                .SelectMany(chunk => chunk.Steps)
                .Select(step => step.InputIndex)
                .ToArray());
    }

    [Fact]
    public void ExplicitAllowedOrientations_AreUsed_WhenGeometryRequiresThem()
    {
        var pallets = new[] { TestHelpers.Pallet("p1", 500, 400, 1000) };
        var types = new[]
        {
            TestHelpers.Type("sideways", 600, 400, 300, OrientationSet.From(Orientation.DHW)),
        };
        var items = new[] { TestHelpers.Item("i1", "sideways") };
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        TestHelpers.AssertValid(result, request);
        Assert.Equal(
            Orientation.DHW,
            Assert.Single(result.FinalLayout!.AllPlacements).Orientation);
    }

    private static (int MaxDropMm, double WorstTopDeviation, double LateralGapRatio, double Fill) ComputeMetrics(
        PalletizationResult result)
    {
        long boundingVolume = 0;
        long roofVolume = 0;
        long occupiedVolume = 0;
        var maxDrop = 0;
        foreach (var pallet in result.Evaluation!.PalletMetrics)
        {
            if (pallet.IsEmpty || pallet.TopSurface is null)
            {
                continue;
            }

            maxDrop = Math.Max(maxDrop, pallet.TopSurface.MaxDropMm);
            boundingVolume += pallet.BoundingVolumeMm3;
            roofVolume += pallet.TopSurface.FootprintAreaMm2 * pallet.TopSurface.TopHeightMm;
            occupiedVolume += pallet.OccupiedVolumeMm3;
        }

        var gapRatio = boundingVolume > 0
            ? Math.Max(0, boundingVolume - roofVolume) / (double)boundingVolume
            : 0;
        var fill = roofVolume > 0 ? occupiedVolume / (double)roofVolume : 0;
        var worstDeviation = result.Evaluation.Aggregate.WorstTopDeviation is { } ratio
            ? ratio.Numerator / (double)ratio.Denominator
            : 0;
        return (maxDrop, worstDeviation, gapRatio, fill);
    }
}
