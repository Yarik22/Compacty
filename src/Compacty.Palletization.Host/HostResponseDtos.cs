namespace Compacty.Palletization.Host;

internal sealed class SolveResponseDto
{
    public bool Ok { get; set; }
    public ErrorDto? Error { get; set; }
    public string? Status { get; set; }
    public OptimizerDto? Optimizer { get; set; }
    public FinalLayoutDto? FinalLayout { get; set; }
    public EvaluationDto? Evaluation { get; set; }
    public List<UnplacedDto>? Unplaced { get; set; }
    public List<InputErrorDto>? InputErrors { get; set; }
    public DiagnosticsDto? Diagnostics { get; set; }
    public PickingPlanDto? PickingPlan { get; set; }
}

internal sealed class ErrorDto
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

internal sealed class OptimizerDto
{
    public string Id { get; set; } = string.Empty;
    public int? BeamWidth { get; set; }
}

internal sealed class FinalLayoutDto
{
    public List<PalletLayoutDto> Pallets { get; set; } = new();
    public List<string> UnplacedItemIds { get; set; } = new();
    public List<NoteDto> Notes { get; set; } = new();
}

internal sealed class PalletLayoutDto
{
    public PalletOutDto Pallet { get; set; } = new();
    public List<PlacementOutDto> Placements { get; set; } = new();
}

internal sealed class PalletOutDto
{
    public string Id { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Depth { get; set; }
    public int MaxHeight { get; set; }
}

internal sealed class PlacementOutDto
{
    public string ItemId { get; set; } = string.Empty;
    public string TypeId { get; set; } = string.Empty;
    public string PalletId { get; set; } = string.Empty;
    public string Orientation { get; set; } = string.Empty;
    public Vec3OutDto Origin { get; set; } = new();
    public SizeOutDto Size { get; set; } = new();
}

internal sealed class Vec3OutDto
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
}

internal sealed class SizeOutDto
{
    public int Width { get; set; }
    public int Depth { get; set; }
    public int Height { get; set; }
}

internal sealed class NoteDto
{
    public string Kind { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? RelatedItemId { get; set; }
    public string? PalletId { get; set; }
    public string SourceRuleId { get; set; } = string.Empty;
}

internal sealed class UnplacedDto
{
    public string ItemId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, int> RejectionCounts { get; set; } = new();
}

internal sealed class InputErrorDto
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

internal sealed class DiagnosticsDto
{
    public int CandidatesEvaluated { get; set; }
    public int CandidatesAccepted { get; set; }
    public long ItemsProcessed { get; set; }
}

internal sealed class EvaluationDto
{
    public bool HardConstraintsValid { get; set; }
    public bool WithinToleranceGates { get; set; }
    public int PlacedCount { get; set; }
    public int TotalItemCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string TieBreakKey { get; set; } = string.Empty;
    public List<ViolationDto> Violations { get; set; } = new();
    public List<GateViolationDto> GateViolations { get; set; } = new();
    public AggregateDto Aggregate { get; set; } = new();
    public List<PalletMetricsDto> Pallets { get; set; } = new();
}

internal sealed class ViolationDto
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ItemId { get; set; }
    public string? PalletId { get; set; }
}

internal sealed class GateViolationDto
{
    public string PalletId { get; set; } = string.Empty;
    public string Gate { get; set; } = string.Empty;
    public string Actual { get; set; } = string.Empty;
    public string Limit { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

internal sealed class AggregateDto
{
    public int UsedPalletCount { get; set; }
    public string? WorstPerimeter { get; set; }
    public string? WorstTopDeviation { get; set; }
    public string? WorstFreeSpace { get; set; }
    public string? WeightedFreeSpace { get; set; }
    public string? TotalFreeSpace { get; set; }
    public string? Imbalance { get; set; }
    public string? MinOccupancy { get; set; }
    public string? MaxOccupancy { get; set; }
}

internal sealed class PalletMetricsDto
{
    public string PalletId { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public long OccupiedVolumeMm3 { get; set; }
    public long BoundingVolumeMm3 { get; set; }
    public string Occupancy { get; set; } = string.Empty;
    public string? FreeSpace { get; set; }
    public PerimeterDto? Perimeter { get; set; }
    public TopSurfaceDto? TopSurface { get; set; }
}

internal sealed class PerimeterDto
{
    public string NegativeX { get; set; } = string.Empty;
    public string PositiveX { get; set; } = string.Empty;
    public string NegativeY { get; set; } = string.Empty;
    public string PositiveY { get; set; } = string.Empty;
    public string Worst { get; set; } = string.Empty;
    public string Average { get; set; } = string.Empty;
}

internal sealed class TopSurfaceDto
{
    public string Deviation { get; set; } = string.Empty;
    public int MaxDropMm { get; set; }
    public int TopHeightMm { get; set; }
    public int EpsilonMm { get; set; }
    public long FootprintAreaMm2 { get; set; }
}

internal sealed class PickingPlanDto
{
    public List<NoteDto> Notes { get; set; } = new();
    public List<PickingChunkDto> Chunks { get; set; } = new();
}

internal sealed class PickingChunkDto
{
    public int Number { get; set; }
    public long TotalVolumeMm3 { get; set; }
    public List<PickingStepDto> Steps { get; set; } = new();
}

internal sealed class PickingStepDto
{
    public int InputIndex { get; set; }
    public PlacementOutDto Placement { get; set; } = new();
    public List<NoteDto> Notes { get; set; } = new();
}
