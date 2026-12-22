using Compacty.Palletization.Analysis;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Picking;
using Compacty.Palletization.Scoring;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    private static object MapResult(
        PalletizationResult result,
        Dictionary<string, (string TypeId, Size3 Size)> lookup,
        IPlacementOptimizer? optimizer)
    {
        return new
        {
            ok = true,
            error = (object?)null,
            status = result.Status.ToString(),
            optimizer = optimizer is null ? null : MapOptimizer(optimizer),
            finalLayout = MapLayout(result.FinalLayout, lookup),
            evaluation = MapEvaluation(result.Evaluation),
            unplaced = result.Unplaced.Select(MapUnplaced).ToList(),
            inputErrors = result.InputErrors.Select(e => new { code = e.Code, message = e.Message }).ToList(),
            diagnostics = MapDiagnostics(result.Diagnostics),
            pickingPlan = MapPickingPlan(result.PickingPlan, lookup),
        };
    }

    private static object MapOptimizer(IPlacementOptimizer optimizer) => optimizer switch
    {
        BeamSearchOptimizer beam => new { id = beam.Id, beamWidth = (int?)beam.BeamWidth },
        _ => new { id = optimizer.Id, beamWidth = (int?)null },
    };

    private static object? MapLayout(FinalLayout? layout, Dictionary<string, (string TypeId, Size3 Size)> lookup)
    {
        if (layout is null)
        {
            return null;
        }

        return new
        {
            pallets = layout.Pallets.Select(p => new
            {
                pallet = new { id = p.Pallet.Id.Value, width = p.Pallet.Width, depth = p.Pallet.Depth, maxHeight = p.Pallet.MaxHeight },
                placements = p.Placements.Select(pl => MapPlacement(pl, lookup)).ToList(),
            }).ToList(),
            unplacedItemIds = layout.Unplaced.Select(id => id.Value).ToList(),
            notes = layout.Notes.Select(MapNote).ToList(),
        };
    }

    private static object MapPlacement(Placement placement, Dictionary<string, (string TypeId, Size3 Size)> lookup)
    {
        string typeId = string.Empty;
        var size = new Size3Dto(0, 0, 0);
        if (lookup.TryGetValue(placement.ItemId.Value, out var info))
        {
            typeId = info.TypeId;
            var applied = OrientationGeometry.Apply(placement.Orientation, info.Size);
            size = new Size3Dto(applied.Width, applied.Depth, applied.Height);
        }

        return new
        {
            itemId = placement.ItemId.Value,
            typeId,
            palletId = placement.PalletId.Value,
            orientation = placement.Orientation.ToString(),
            origin = new { x = placement.Origin.X, y = placement.Origin.Y, z = placement.Origin.Z },
            size = new { width = size.Width, depth = size.Depth, height = size.Height },
        };
    }

    private static object MapNote(InformationalNote note) => new
    {
        kind = note.Kind.ToString(),
        text = note.Text,
        relatedItemId = note.RelatedItemId?.Value,
        palletId = note.PalletId?.Value,
        sourceRuleId = note.SourceRuleId,
    };

    private static object? MapDiagnostics(OptimizationDiagnostics? d)
    {
        if (d is null) return null;
        return new { candidatesEvaluated = d.CandidatesEvaluated, candidatesAccepted = d.CandidatesAccepted, itemsProcessed = d.ItemsProcessed };
    }

    private static object MapUnplaced(UnplacedItem u) => new
    {
        itemId = u.ItemId.Value,
        code = u.Code.ToString(),
        message = u.Message,
        rejectionCounts = u.RejectionCounts.ToDictionary(kv => kv.Key, kv => kv.Value),
    };

    private static object? MapEvaluation(SolutionEvaluation? e)
    {
        if (e is null) return null;
        return new
        {
            hardConstraintsValid = e.HardConstraintsValid,
            withinToleranceGates = e.WithinToleranceGates,
            placedCount = e.PlacedCount,
            totalItemCount = e.TotalItemCount,
            status = e.Status.ToString(),
            tieBreakKey = e.TieBreakKey,
            violations = e.Violations.Select(MapViolation).ToList(),
            gateViolations = e.GateViolations.Select(MapGateViolation).ToList(),
            aggregate = MapAggregate(e.Aggregate),
            pallets = e.PalletMetrics.Select(MapPalletMetrics).ToList(),
        };
    }

    private static object MapViolation(Violation v) => new
    {
        code = v.Code,
        message = v.Message,
        itemId = v.ItemId?.Value,
        palletId = v.PalletId?.Value,
    };

    private static object MapGateViolation(GateViolation g) => new
    {
        palletId = g.PalletId.Value,
        gate = g.Gate,
        actual = RatioString(g.Actual),
        limit = RatioString(g.Limit),
        message = g.Message,
    };

    private static object MapAggregate(AggregateMetrics a) => new
    {
        usedPalletCount = a.UsedPalletCount,
        worstPerimeter = RatioString(a.WorstPerimeter),
        worstTopDeviation = RatioString(a.WorstTopDeviation),
        worstFreeSpace = RatioString(a.WorstFreeSpace),
        weightedFreeSpace = RatioString(a.WeightedFreeSpace),
        totalFreeSpace = RatioString(a.TotalFreeSpace),
        imbalance = RatioString(a.Imbalance),
        minOccupancy = RatioString(a.MinOccupancy),
        maxOccupancy = RatioString(a.MaxOccupancy),
    };

    private static object MapPalletMetrics(PalletMetrics p) => new
    {
        palletId = p.Pallet.Id.Value,
        itemCount = p.ItemCount,
        occupiedVolumeMm3 = p.OccupiedVolumeMm3,
        boundingVolumeMm3 = p.BoundingVolumeMm3,
        occupancy = RatioString(p.Occupancy),
        freeSpace = RatioString(p.FreeSpace),
        perimeter = p.Perimeter is null ? null : new
        {
            negativeX = RatioString(p.Perimeter.NegativeX),
            positiveX = RatioString(p.Perimeter.PositiveX),
            negativeY = RatioString(p.Perimeter.NegativeY),
            positiveY = RatioString(p.Perimeter.PositiveY),
            worst = RatioString(p.Perimeter.Worst),
            average = RatioString(p.Perimeter.Average),
        },
        topSurface = p.TopSurface is null ? null : new
        {
            deviation = RatioString(p.TopSurface.Deviation),
            maxDropMm = p.TopSurface.MaxDropMm,
            topHeightMm = p.TopSurface.TopHeightMm,
            epsilonMm = p.TopSurface.EpsilonMm,
            footprintAreaMm2 = p.TopSurface.FootprintAreaMm2,
        },
    };

    private static object? MapPickingPlan(PickingPlan? plan, Dictionary<string, (string TypeId, Size3 Size)> lookup)
    {
        if (plan is null) return null;
        return new
        {
            notes = plan.Notes.Select(MapNote).ToList(),
            chunks = plan.Chunks.Select(c => new
            {
                number = c.Number,
                totalVolumeMm3 = c.TotalVolumeMm3,
                steps = c.Steps.Select(s => new
                {
                    inputIndex = s.InputIndex,
                    placement = MapPlacement(s.Placement, lookup),
                    notes = s.Notes.Select(MapNote).ToList(),
                }).ToList(),
            }).ToList(),
        };
    }

    private static string RatioString(Ratio ratio) => ratio.ToString();
    private static string? RatioString(Ratio? ratio) => ratio?.ToString();

    private readonly record struct Size3Dto(int Width, int Depth, int Height);
}

