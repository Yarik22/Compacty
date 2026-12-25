using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class SurfaceQualityTests
{
    [Fact]
    public void SingleFlatLayer_HasNoDepressionsOrGaps()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var boxes = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(400, 0, 0), new Size3(400, 300, 200)),
        };

        var report = SurfaceQuality.Evaluate(new[] { pallet }, new[] { boxes });

        Assert.Equal(1, report.UsedPalletCount);
        Assert.Equal(0, report.MaxDropMm);
        Assert.Equal(0, report.WorstTopDeviation);
        Assert.Equal(0, report.WorstDeepDepressionRatio);
        Assert.Equal(0, report.LateralGapRatio);
        Assert.Equal(1, report.GapFree, 6);
        Assert.Equal(1, report.Fill, 6);
        Assert.Equal(200, report.MaxTopHeightMm);
    }

    [Fact]
    public void EmptyColumnInsideBoundingBox_IsLateralGap_EmptyFloorOutsideStackIsNot()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var boxesWithHole = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(600, 0, 0), new Size3(400, 300, 200)),
        };
        var hole = SurfaceQuality.Evaluate(new[] { pallet }, new[] { boxesWithHole });

        Assert.Equal(0, hole.MaxDropMm);
        Assert.True(hole.LateralGapRatio > 0);
        Assert.Equal(1, hole.Fill, 6);

        var compactAtCorner = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 200)),
        };
        var corner = SurfaceQuality.Evaluate(new[] { pallet }, new[] { compactAtCorner });
        Assert.Equal(0, corner.LateralGapRatio);
        Assert.Equal(1, corner.GapFree, 6);
    }

    [Fact]
    public void CoverageAndPerimeter_MeasureFullPalletFootprint()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var cornerBox = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 200)),
        };
        var corner = SurfaceQuality.Evaluate(new[] { pallet }, new[] { cornerBox });
        Assert.Equal(0.125, corner.Coverage, 6);
        Assert.Equal(0.125, corner.WorstPalletCoverage, 6);
        Assert.Equal(0.175, corner.PerimeterCoverage, 6);

        var full = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(400, 0, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(800, 0, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(0, 300, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(400, 300, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(800, 300, 0), new Size3(400, 300, 200)),
            Box3.FromOriginSize(new Vec3(0, 600, 0), new Size3(400, 200, 200)),
            Box3.FromOriginSize(new Vec3(400, 600, 0), new Size3(400, 200, 200)),
            Box3.FromOriginSize(new Vec3(800, 600, 0), new Size3(400, 200, 200)),
        };
        var fullReport = SurfaceQuality.Evaluate(new[] { pallet }, new[] { full });
        Assert.Equal(1.0, fullReport.Coverage, 6);
        Assert.Equal(1.0, fullReport.PerimeterCoverage, 6);
    }

    [Fact]
    public void DeepDepression_ReportsDepthAndArea()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var boxes = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 500)),
            Box3.FromOriginSize(new Vec3(400, 0, 0), new Size3(400, 300, 250)),
        };

        var report = SurfaceQuality.Evaluate(new[] { pallet }, new[] { boxes });

        Assert.Equal(250, report.MaxDropMm);
        Assert.Equal(0.5, report.WorstTopDeviation, 6);
        Assert.Equal(0.5, report.WorstDeepDepressionRatio, 6);
        Assert.Equal(500, report.MaxTopHeightMm);
        Assert.True(report.LateralGapRatio < 1e-9);
    }

    [Fact]
    public void LocalStep100To150_IsNotDeepButCountsAsAreaDeviation()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var boxes = new[]
        {
            Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 500)),
            Box3.FromOriginSize(new Vec3(400, 0, 0), new Size3(400, 300, 400)),
        };

        var report = SurfaceQuality.Evaluate(new[] { pallet }, new[] { boxes });

        Assert.Equal(100, report.MaxDropMm);
        Assert.Equal(0.5, report.WorstTopDeviation, 6);
        Assert.Equal(0.0, report.WorstDeepDepressionRatio, 6);
    }

    [Fact]
    public void TwoPallets_ExcludeEmptyFromUsedButCountItInBalance()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1800),
            TestHelpers.Pallet("p2", 1200, 800, 1800),
        };
        var boxes = new[]
        {
            new[]
            {
                Box3.FromOriginSize(new Vec3(0, 0, 0), new Size3(400, 300, 200)),
            },
            Array.Empty<Box3>(),
        };

        var report = SurfaceQuality.Evaluate(pallets, boxes);

        Assert.Equal(1, report.UsedPalletCount);
        Assert.Single(report.Pallets);
        Assert.True(report.Imbalance > 0);
        Assert.True(report.Balance < 1);
    }

    [Fact]
    public void EmptyInput_ReturnsEmptyReport()
    {
        var report = SurfaceQuality.Evaluate(
            new[] { TestHelpers.Pallet("p", 1200, 800, 1800) },
            new[] { Array.Empty<Box3>() });

        Assert.Equal(0, report.UsedPalletCount);
        Assert.Equal(0, report.MaxDropMm);
        Assert.Equal(1, report.GapFree, 6);
        Assert.Empty(report.Pallets);
    }
}
