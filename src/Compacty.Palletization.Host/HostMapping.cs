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
    private static SolveResponseDto MapResult(
        PalletizationResult result,
        Dictionary<string, (string TypeId, Size3 Size)> lookup,
        IPlacementOptimizer? optimizer)
    {
        return new SolveResponseDto
        {
            Ok = true,
            Error = null,
            Status = result.Status.ToString(),
            Optimizer = optimizer is null ? null : MapOptimizer(optimizer),
            FinalLayout = MapLayout(result.FinalLayout, lookup),
            Evaluation = MapEvaluation(result.Evaluation),
            Unplaced = result.Unplaced.Select(MapUnplaced).ToList(),
            InputErrors = result.InputErrors.Select(e => new InputErrorDto { Code = e.Code, Message = e.Message }).ToList(),
            Diagnostics = MapDiagnostics(result.Diagnostics),
            PickingPlan = MapPickingPlan(result.PickingPlan, lookup),
        };
    }

    private static OptimizerDto MapOptimizer(IPlacementOptimizer optimizer) => optimizer switch
    {
        BeamSearchOptimizer beam => new OptimizerDto { Id = beam.Id, BeamWidth = beam.BeamWidth },
        _ => new OptimizerDto { Id = optimizer.Id, BeamWidth = null },
    };

    private static FinalLayoutDto? MapLayout(FinalLayout? layout, Dictionary<string, (string TypeId, Size3 Size)> lookup)
    {
        if (layout is null)
        {
            return null;
        }

        return new FinalLayoutDto
        {
            Pallets = layout.Pallets.Select(p => new PalletLayoutDto
            {
                Pallet = new PalletOutDto
                {
                    Id = p.Pallet.Id.Value,
                    Width = p.Pallet.Width,
                    Depth = p.Pallet.Depth,
                    MaxHeight = p.Pallet.MaxHeight,
                },
                Placements = p.Placements.Select(pl => MapPlacement(pl, lookup)).ToList(),
            }).ToList(),
            UnplacedItemIds = layout.Unplaced.Select(id => id.Value).ToList(),
            Notes = layout.Notes.Select(MapNote).ToList(),
        };
    }

    private static PlacementOutDto MapPlacement(Placement placement, Dictionary<string, (string TypeId, Size3 Size)> lookup)
    {
        string typeId = string.Empty;
        var size = new SizeOutDto();
        if (lookup.TryGetValue(placement.ItemId.Value, out var info))
        {
            typeId = info.TypeId;
            var applied = OrientationGeometry.Apply(placement.Orientation, info.Size);
            size = new SizeOutDto { Width = applied.Width, Depth = applied.Depth, Height = applied.Height };
        }

        return new PlacementOutDto
        {
            ItemId = placement.ItemId.Value,
            TypeId = typeId,
            PalletId = placement.PalletId.Value,
            Orientation = placement.Orientation.ToString(),
            Origin = new Vec3OutDto
            {
                X = placement.Origin.X,
                Y = placement.Origin.Y,
                Z = placement.Origin.Z,
            },
            Size = size,
        };
    }

    private static NoteDto MapNote(InformationalNote note) => new()
    {
        Kind = note.Kind.ToString(),
        Text = note.Text,
        RelatedItemId = note.RelatedItemId?.Value,
        PalletId = note.PalletId?.Value,
        SourceRuleId = note.SourceRuleId,
    };

    private static DiagnosticsDto? MapDiagnostics(OptimizationDiagnostics? d)
    {
        if (d is null) return null;
        return new DiagnosticsDto
        {
            CandidatesEvaluated = d.CandidatesEvaluated,
            CandidatesAccepted = d.CandidatesAccepted,
            ItemsProcessed = d.ItemsProcessed,
        };
    }

    private static UnplacedDto MapUnplaced(UnplacedItem u) => new()
    {
        ItemId = u.ItemId.Value,
        Code = u.Code.ToString(),
        Message = u.Message,
        RejectionCounts = u.RejectionCounts.ToDictionary(kv => kv.Key, kv => kv.Value),
    };

    private static EvaluationDto? MapEvaluation(SolutionEvaluation? e)
    {
        if (e is null) return null;
        return new EvaluationDto
        {
            HardConstraintsValid = e.HardConstraintsValid,
            WithinToleranceGates = e.WithinToleranceGates,
            PlacedCount = e.PlacedCount,
            TotalItemCount = e.TotalItemCount,
            Status = e.Status.ToString(),
            TieBreakKey = e.TieBreakKey,
            Violations = e.Violations.Select(MapViolation).ToList(),
            GateViolations = e.GateViolations.Select(MapGateViolation).ToList(),
            Aggregate = MapAggregate(e.Aggregate),
            Pallets = e.PalletMetrics.Select(MapPalletMetrics).ToList(),
        };
    }

    private static ViolationDto MapViolation(Violation v) => new()
    {
        Code = v.Code,
        Message = v.Message,
        ItemId = v.ItemId?.Value,
        PalletId = v.PalletId?.Value,
    };

    private static GateViolationDto MapGateViolation(GateViolation g) => new()
    {
        PalletId = g.PalletId.Value,
        Gate = g.Gate,
        Actual = g.Actual.ToString(),
        Limit = g.Limit.ToString(),
        Message = g.Message,
    };

    private static AggregateDto MapAggregate(AggregateMetrics a) => new()
    {
        UsedPalletCount = a.UsedPalletCount,
        WorstPerimeter = a.WorstPerimeter?.ToString(),
        WorstTopDeviation = a.WorstTopDeviation?.ToString(),
        WorstFreeSpace = a.WorstFreeSpace?.ToString(),
        WeightedFreeSpace = a.WeightedFreeSpace?.ToString(),
        TotalFreeSpace = a.TotalFreeSpace?.ToString(),
        Imbalance = a.Imbalance?.ToString(),
        MinOccupancy = a.MinOccupancy?.ToString(),
        MaxOccupancy = a.MaxOccupancy?.ToString(),
    };

    private static PalletMetricsDto MapPalletMetrics(PalletMetrics p) => new()
    {
        PalletId = p.Pallet.Id.Value,
        ItemCount = p.ItemCount,
        OccupiedVolumeMm3 = p.OccupiedVolumeMm3,
        BoundingVolumeMm3 = p.BoundingVolumeMm3,
        Occupancy = p.Occupancy.ToString(),
        FreeSpace = p.FreeSpace?.ToString(),
        Perimeter = p.Perimeter is null ? null : new PerimeterDto
        {
            NegativeX = p.Perimeter.NegativeX.ToString(),
            PositiveX = p.Perimeter.PositiveX.ToString(),
            NegativeY = p.Perimeter.NegativeY.ToString(),
            PositiveY = p.Perimeter.PositiveY.ToString(),
            Worst = p.Perimeter.Worst.ToString(),
            Average = p.Perimeter.Average.ToString(),
        },
        TopSurface = p.TopSurface is null ? null : new TopSurfaceDto
        {
            Deviation = p.TopSurface.Deviation.ToString(),
            MaxDropMm = p.TopSurface.MaxDropMm,
            TopHeightMm = p.TopSurface.TopHeightMm,
            EpsilonMm = p.TopSurface.EpsilonMm,
            FootprintAreaMm2 = p.TopSurface.FootprintAreaMm2,
        },
    };

    private static PickingPlanDto? MapPickingPlan(PickingPlan? plan, Dictionary<string, (string TypeId, Size3 Size)> lookup)
    {
        if (plan is null) return null;
        return new PickingPlanDto
        {
            Notes = plan.Notes.Select(MapNote).ToList(),
            Chunks = plan.Chunks.Select(c => new PickingChunkDto
            {
                Number = c.Number,
                TotalVolumeMm3 = c.TotalVolumeMm3,
                Steps = c.Steps.Select(s => new PickingStepDto
                {
                    InputIndex = s.InputIndex,
                    Placement = MapPlacement(s.Placement, lookup),
                    Notes = s.Notes.Select(MapNote).ToList(),
                }).ToList(),
            }).ToList(),
        };
    }
}
