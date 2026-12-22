using System.Collections.ObjectModel;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;

namespace Compacty.Palletization.Analysis;

public sealed record PerimeterMeasurement(
    Ratio NegativeX,
    Ratio PositiveX,
    Ratio NegativeY,
    Ratio PositiveY)
{
    public Ratio Worst
    {
        get
        {
            var worst = NegativeX;
            if (PositiveX > worst) worst = PositiveX;
            if (NegativeY > worst) worst = NegativeY;
            if (PositiveY > worst) worst = PositiveY;
            return worst;
        }
    }

    public Ratio Average => (NegativeX + PositiveX + NegativeY + PositiveY) / 4;

    public Ratio this[PalletSide side] => side switch
    {
        PalletSide.NegativeX => NegativeX,
        PalletSide.PositiveX => PositiveX,
        PalletSide.NegativeY => NegativeY,
        PalletSide.PositiveY => PositiveY,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown pallet side."),
    };
}

public sealed record TopSurfaceMeasurement(
    Ratio Deviation,
    int MaxDropMm,
    int TopHeightMm,
    int EpsilonMm,
    long FootprintAreaMm2);

/// <summary>Metrics of one pallet. Form metrics are null for an empty pallet.</summary>
public sealed record PalletMetrics(
    PalletSpec Pallet,
    int ItemCount,
    long OccupiedVolumeMm3,
    long BoundingVolumeMm3,
    Ratio Occupancy,
    Ratio? FreeSpace,
    PerimeterMeasurement? Perimeter,
    TopSurfaceMeasurement? TopSurface)
{
    public bool IsEmpty => ItemCount == 0;
    public bool IsUsed => ItemCount > 0;
}

/// <summary>Summary metrics over non-empty pallets only.</summary>
public sealed record AggregateMetrics(
    int UsedPalletCount,
    Ratio? WorstPerimeter,
    Ratio? WorstTopDeviation,
    Ratio? WorstFreeSpace,
    Ratio? WeightedFreeSpace,
    Ratio? TotalFreeSpace,
    Ratio? Imbalance,
    Ratio? MinOccupancy,
    Ratio? MaxOccupancy);

public sealed record LayoutMeasurements(
    IReadOnlyList<PalletMetrics> Pallets,
    AggregateMetrics Aggregate)
{
    public PalletMetrics ForPallet(PalletId id) => Pallets.Single(p => p.Pallet.Id == id);
}

/// <summary>
/// Measures raw metrics without applying any tolerance gates. All arithmetic is exact:
/// millimetres, square/cubic millimetres and rational ratios.
/// </summary>
public sealed class LayoutAnalyzer
{
    public LayoutMeasurements Analyze(FinalLayout layout, PalletizationProblem problem)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(problem);

        var epsilon = problem.Settings.Gates.TopEpsilonMm;
        var result = new List<PalletMetrics>();

        foreach (var palletLayout in layout.Pallets)
        {
            var pallet = palletLayout.Pallet;
            var boxes = new List<Box3>();
            long occupiedVolume = 0;

            foreach (var placement in palletLayout.Placements)
            {
                var size = problem.Catalog.GetSize(placement.ItemId);
                boxes.Add(OrientationGeometry.Place(size, placement.Orientation, placement.Origin));
                occupiedVolume += size.Volume;
            }

            var itemCount = boxes.Count;
            var occupancy = itemCount == 0
                ? Ratio.Zero
                : Ratio.Create(occupiedVolume, pallet.PalletVolume);

            if (itemCount == 0)
            {
                result.Add(new PalletMetrics(pallet, 0, 0, 0, Ratio.Zero, null, null, null));
                continue;
            }

            var (boundingVolume, freeSpace) = ComputeFreeSpace(boxes, occupiedVolume);
            var perimeter = ComputePerimeter(boxes, pallet);
            var topSurface = ComputeTopSurface(boxes, epsilon);

            result.Add(new PalletMetrics(
                pallet,
                itemCount,
                occupiedVolume,
                boundingVolume,
                occupancy,
                freeSpace,
                perimeter,
                topSurface));
        }

        var aggregate = ComputeAggregate(result);
        return new LayoutMeasurements(new ReadOnlyCollection<PalletMetrics>(result), aggregate);
    }

    private static (long BoundingVolume, Ratio FreeSpace) ComputeFreeSpace(List<Box3> boxes, long occupiedVolume)
    {
        var minX = boxes.Min(b => b.MinX);
        var minY = boxes.Min(b => b.MinY);
        var minZ = boxes.Min(b => b.MinZ);
        var maxX = boxes.Max(b => b.MaxX);
        var maxY = boxes.Max(b => b.MaxY);
        var maxZ = boxes.Max(b => b.MaxZ);

        var boundingVolume = (long)(maxX - minX) * (maxY - minY) * (maxZ - minZ);
        if (boundingVolume <= 0)
        {
            return (0, Ratio.Zero);
        }

        var free = boundingVolume - occupiedVolume;
        return (boundingVolume, free <= 0 ? Ratio.Zero : Ratio.Create(free, boundingVolume));
    }

    private static TopSurfaceMeasurement ComputeTopSurface(List<Box3> boxes, int epsilon)
    {
        var field = HeightField.Build(boxes);
        return ComputeTopSurface(field, epsilon);
    }

    private static TopSurfaceMeasurement ComputeTopSurface(HeightField field, int epsilon)
    {
        if (field.IsEmpty)
        {
            return new TopSurfaceMeasurement(Ratio.Zero, 0, 0, epsilon, 0);
        }

        var topHeight = field.MaxHeight();
        long footprintArea = 0;
        long lowArea = 0;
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
                var cellArea = (long)dx * dy;
                footprintArea += cellArea;
                if (topHeight - h > epsilon)
                {
                    lowArea += cellArea;
                }
            }
        }

        var maxDrop = topHeight - field.MinCoveredHeight();
        var deviation = footprintArea > 0 ? Ratio.Create(lowArea, footprintArea) : Ratio.Zero;
        return new TopSurfaceMeasurement(deviation, maxDrop, topHeight, epsilon, footprintArea);
    }

    private static PerimeterMeasurement ComputePerimeter(List<Box3> boxes, PalletSpec pallet)
    {
        var zMax = boxes.Max(b => b.MaxZ);
        return new PerimeterMeasurement(
            ComputeSide(boxes, pallet, PalletSide.NegativeX, zMax),
            ComputeSide(boxes, pallet, PalletSide.PositiveX, zMax),
            ComputeSide(boxes, pallet, PalletSide.NegativeY, zMax),
            ComputeSide(boxes, pallet, PalletSide.PositiveY, zMax));
    }

    private static Ratio ComputeSide(List<Box3> boxes, PalletSpec pallet, PalletSide side, int zMax)
    {
        var alongX = side is PalletSide.NegativeY or PalletSide.PositiveY;
        var uLimit = alongX ? pallet.Width : pallet.Depth;
        if (zMax <= 0 || uLimit <= 0)
        {
            return Ratio.Zero;
        }

        // Projected rectangles in (u, v) = (X or Y, Z) space, clipped to the pallet side domain.
        var projected = new List<(int U1, int U2, int V1, int V2, int F)>();
        foreach (var box in boxes)
        {
            var u1 = alongX ? box.MinX : box.MinY;
            var u2 = alongX ? box.MaxX : box.MaxY;
            var cu1 = Math.Clamp(u1, 0, uLimit);
            var cu2 = Math.Clamp(u2, 0, uLimit);
            var cv1 = Math.Clamp(box.MinZ, 0, zMax);
            var cv2 = Math.Clamp(box.MaxZ, 0, zMax);
            if (cu1 >= cu2 || cv1 >= cv2)
            {
                continue;
            }

            var f = side switch
            {
                PalletSide.NegativeX => box.MinX,
                PalletSide.PositiveX => box.MaxX,
                PalletSide.NegativeY => box.MinY,
                PalletSide.PositiveY => box.MaxY,
                _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown pallet side."),
            };
            projected.Add((cu1, cu2, cv1, cv2, f));
        }

        var fullDistance = side is PalletSide.NegativeX or PalletSide.PositiveX
            ? pallet.Width
            : pallet.Depth;

        // A side projection covers the pallet face area uLimit * zMax; each cell's deviation depth is
        // relative to the full width (for X sides) or depth (for Y sides), so the shared denominator
        // of all four sides is W * D * zMax and each side ratio is within [0, 1] for non-overhanging stacks.
        var denominator = (long)pallet.Width * pallet.Depth * zMax;
        if (projected.Count == 0)
        {
            return Ratio.One;
        }

        var uEdges = new SortedSet<int> { 0, uLimit };
        var vEdges = new SortedSet<int> { 0, zMax };
        foreach (var r in projected)
        {
            uEdges.Add(r.U1);
            uEdges.Add(r.U2);
            vEdges.Add(r.V1);
            vEdges.Add(r.V2);
        }

        var us = uEdges.ToArray();
        var vs = vEdges.ToArray();
        var boundary = side switch
        {
            PalletSide.NegativeX or PalletSide.NegativeY => 0,
            PalletSide.PositiveX => pallet.Width,
            PalletSide.PositiveY => pallet.Depth,
            _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown pallet side."),
        };
        var isPositive = side is PalletSide.PositiveX or PalletSide.PositiveY;

        long deviationArea = 0;
        for (var iu = 0; iu + 1 < us.Length; iu++)
        {
            var du = us[iu + 1] - us[iu];
            if (du == 0)
            {
                continue;
            }

            for (var iv = 0; iv + 1 < vs.Length; iv++)
            {
                var dv = vs[iv + 1] - vs[iv];
                if (dv == 0)
                {
                    continue;
                }

                int? face = null;
                foreach (var r in projected)
                {
                    if (r.U1 <= us[iu] && us[iu + 1] <= r.U2 && r.V1 <= vs[iv] && vs[iv + 1] <= r.V2)
                    {
                        if (face is null)
                        {
                            face = r.F;
                        }
                        else if (isPositive)
                        {
                            if (r.F > face.Value) face = r.F;
                        }
                        else if (r.F < face.Value)
                        {
                            face = r.F;
                        }
                    }
                }

                var distance = face is null ? fullDistance : Math.Abs(boundary - face.Value);
                deviationArea += (long)distance * du * dv;
            }
        }

        return Ratio.Create(deviationArea, denominator);
    }

    private static AggregateMetrics ComputeAggregate(List<PalletMetrics> metrics)
    {
        var used = metrics.Where(m => m.IsUsed).ToList();
        if (used.Count == 0)
        {
            return new AggregateMetrics(0, null, null, null, null, null, null, null, null);
        }

        var worstPerimeter = used.Max(m => m.Perimeter!.Worst);
        var worstTop = used.Max(m => m.TopSurface!.Deviation);
        var worstFreeSpace = used.Max(m => m.FreeSpace!.Value);
        var maxOccupancy = used.Max(m => m.Occupancy);
        var minOccupancy = used.Min(m => m.Occupancy);
        var imbalance = maxOccupancy - minOccupancy;

        var totalBounding = used.Sum(m => m.BoundingVolumeMm3);
        var totalOccupied = used.Sum(m => m.OccupiedVolumeMm3);
        var totalFreeSpace = totalBounding > 0
            ? Ratio.Create(Math.Max(0, totalBounding - totalOccupied), totalBounding)
            : Ratio.Zero;

        // Weighted average of FreeSpace_k by V(E_k) equals 1 - sum(V_occ)/sum(V(E)) exactly.
        var weightedFreeSpace = totalFreeSpace;

        return new AggregateMetrics(
            used.Count,
            worstPerimeter,
            worstTop,
            worstFreeSpace,
            weightedFreeSpace,
            totalFreeSpace,
            imbalance,
            minOccupancy,
            maxOccupancy);
    }
}
