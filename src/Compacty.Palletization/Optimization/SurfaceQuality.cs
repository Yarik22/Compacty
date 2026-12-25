using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;

namespace Compacty.Palletization.Optimization;

internal sealed record PalletSurfaceMetrics(
    PalletSpec Pallet,
    int ItemCount,
    int TopHeightMm,
    int MinCoveredHeightMm,
    int MaxDropMm,
    long FootprintAreaMm2,
    long BoundingVolumeMm3,
    long OccupiedVolumeMm3,
    double TopDeviation,
    double DeepDepressionRatio,
    double Fill,
    double LateralGapRatio);

/// <summary>
/// Deterministic surface/density metrics for the automatic palletization objective.
/// The optimizer depends only on Geometry (HeightField/Box3), not on Analysis or Scoring.
/// Empty floor outside the stack bounding box is not counted as a lateral gap; an empty column
/// inside the bounding box is.
/// </summary>
internal sealed record SurfaceQualityReport(
    int UsedPalletCount,
    int MaxDropMm,
    double WorstTopDeviation,
    double WorstDeepDepressionRatio,
    double LateralGapRatio,
    double GapFree,
    double Fill,
    double Balance,
    double Imbalance,
    int MaxTopHeightMm,
    IReadOnlyList<PalletSurfaceMetrics> Pallets)
{
    public double TopPlateauShare => 1.0 - WorstTopDeviation;

    public static SurfaceQualityReport Empty { get; } = new(
        UsedPalletCount: 0,
        MaxDropMm: 0,
        WorstTopDeviation: 0,
        WorstDeepDepressionRatio: 0,
        LateralGapRatio: 0,
        GapFree: 1,
        Fill: 0,
        Balance: 1,
        Imbalance: 0,
        MaxTopHeightMm: 0,
        Pallets: Array.Empty<PalletSurfaceMetrics>());
}

internal static class SurfaceQuality
{
    public const int DefaultTopEpsilonMm = 50;
    public const int DefaultDeepDepressionMm = 150;

    public static SurfaceQualityReport Evaluate(
        IReadOnlyList<PalletSpec> pallets,
        IReadOnlyList<IReadOnlyList<Box3>> boxesByPallet,
        int topEpsilonMm = DefaultTopEpsilonMm,
        int deepDepressionMm = DefaultDeepDepressionMm)
    {
        ArgumentNullException.ThrowIfNull(pallets);
        ArgumentNullException.ThrowIfNull(boxesByPallet);
        if (pallets.Count != boxesByPallet.Count)
        {
            throw new ArgumentException("Pallet and box list counts must match.", nameof(boxesByPallet));
        }

        if (topEpsilonMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(topEpsilonMm));
        }

        if (deepDepressionMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deepDepressionMm));
        }

        if (pallets.Count == 0)
        {
            return SurfaceQualityReport.Empty;
        }

        var minShare = double.MaxValue;
        var maxShare = double.MinValue;
        for (var i = 0; i < pallets.Count; i++)
        {
            long occupied = 0;
            foreach (var box in boxesByPallet[i])
            {
                occupied += (long)box.Width * box.Depth * box.Height;
            }

            var share = (double)occupied / pallets[i].PalletVolume;
            if (share < minShare) minShare = share;
            if (share > maxShare) maxShare = share;
        }

        var metrics = new List<PalletSurfaceMetrics>();
        long totalBoundingVolume = 0;
        long totalGapVolume = 0;
        long totalRoofVolume = 0;
        long totalOccupiedVolume = 0;
        var maxDrop = 0;
        var worstTopDeviation = 0.0;
        var worstDeepDepression = 0.0;
        var maxTopHeight = 0;

        for (var i = 0; i < pallets.Count; i++)
        {
            var pallet = pallets[i];
            var boxes = boxesByPallet[i];
            if (boxes.Count == 0)
            {
                continue;
            }

            var field = HeightField.Build(boxes);
            if (field.IsEmpty)
            {
                continue;
            }

            var topHeight = field.MaxHeight();
            if (topHeight <= 0)
            {
                continue;
            }

            long footprintArea = 0;
            long lowArea = 0;
            long deepArea = 0;
            for (var ix = 0; ix < field.CellCountX; ix++)
            {
                var dx = field.XEdges[ix + 1] - field.XEdges[ix];
                for (var iy = 0; iy < field.CellCountY; iy++)
                {
                    var h = field.GetHeight(ix, iy);
                    if (h <= 0)
                    {
                        continue;
                    }

                    var dy = field.YEdges[iy + 1] - field.YEdges[iy];
                    var area = (long)dx * dy;
                    footprintArea += area;
                    var drop = topHeight - h;
                    if (drop > topEpsilonMm)
                    {
                        lowArea += area;
                    }

                    if (drop > deepDepressionMm)
                    {
                        deepArea += area;
                    }
                }
            }

            if (footprintArea <= 0)
            {
                continue;
            }

            var minCovered = field.MinCoveredHeight();
            var palletMaxDrop = minCovered > 0 ? topHeight - minCovered : 0;
            var topDeviation = (double)lowArea / footprintArea;
            var deepRatio = (double)deepArea / footprintArea;

            var minX = int.MaxValue;
            var minY = int.MaxValue;
            var minZ = int.MaxValue;
            var maxX = int.MinValue;
            var maxY = int.MinValue;
            var maxZ = int.MinValue;
            long occupiedVolume = 0;
            foreach (var box in boxes)
            {
                if (box.Min.X < minX) minX = box.Min.X;
                if (box.Min.Y < minY) minY = box.Min.Y;
                if (box.Min.Z < minZ) minZ = box.Min.Z;
                if (box.Max.X > maxX) maxX = box.Max.X;
                if (box.Max.Y > maxY) maxY = box.Max.Y;
                if (box.Max.Z > maxZ) maxZ = box.Max.Z;
                occupiedVolume += (long)box.Width * box.Depth * box.Height;
            }

            var boundingVolume = Math.Max(0L, (long)(maxX - minX) * (maxY - minY) * (maxZ - minZ));
            var roofVolume = footprintArea * topHeight;
            var gapVolume = Math.Max(0L, boundingVolume - roofVolume);
            var lateralGap = boundingVolume > 0 ? Math.Clamp((double)gapVolume / boundingVolume, 0.0, 1.0) : 0.0;
            var fill = Math.Clamp((double)occupiedVolume / roofVolume, 0.0, 1.0);

            metrics.Add(new PalletSurfaceMetrics(
                pallet,
                boxes.Count,
                topHeight,
                minCovered,
                palletMaxDrop,
                footprintArea,
                boundingVolume,
                occupiedVolume,
                Math.Clamp(topDeviation, 0.0, 1.0),
                Math.Clamp(deepRatio, 0.0, 1.0),
                fill,
                lateralGap));

            totalBoundingVolume += boundingVolume;
            totalGapVolume += gapVolume;
            totalRoofVolume += roofVolume;
            totalOccupiedVolume += occupiedVolume;
            if (palletMaxDrop > maxDrop) maxDrop = palletMaxDrop;
            if (topDeviation > worstTopDeviation) worstTopDeviation = topDeviation;
            if (deepRatio > worstDeepDepression) worstDeepDepression = deepRatio;
            if (topHeight > maxTopHeight) maxTopHeight = topHeight;
        }

        if (metrics.Count == 0)
        {
            return SurfaceQualityReport.Empty;
        }

        var lateralGapRatio = totalBoundingVolume > 0
            ? Math.Clamp((double)totalGapVolume / totalBoundingVolume, 0.0, 1.0)
            : 0.0;
        var aggregateFill = totalRoofVolume > 0
            ? Math.Clamp((double)totalOccupiedVolume / totalRoofVolume, 0.0, 1.0)
            : 0.0;
        var imbalance = pallets.Count > 1
            ? Math.Clamp(maxShare - minShare, 0.0, 1.0)
            : 0.0;

        return new SurfaceQualityReport(
            metrics.Count,
            maxDrop,
            Math.Clamp(worstTopDeviation, 0.0, 1.0),
            Math.Clamp(worstDeepDepression, 0.0, 1.0),
            lateralGapRatio,
            1.0 - lateralGapRatio,
            aggregateFill,
            1.0 - imbalance,
            imbalance,
            maxTopHeight,
            metrics.AsReadOnly());
    }
}
