using System.Text.Json;

namespace Compacty.Palletization.Host;

internal sealed class SolveRequestDto
{
    public List<PalletDto>? Pallets { get; set; }
    public List<ItemTypeDto>? ItemTypes { get; set; }
    public List<ItemDto>? Items { get; set; }
    public SettingsDto? Settings { get; set; }
}

internal sealed class PalletDto
{
    public string? Id { get; set; }
    public int? Width { get; set; }
    public int? Depth { get; set; }
    public int? MaxHeight { get; set; }
}

internal sealed class ItemTypeDto
{
    public string? Id { get; set; }
    public SizeDto? Size { get; set; }
    public List<string>? AllowedOrientations { get; set; }
    public List<string>? Tags { get; set; }
}

internal sealed class ItemDto
{
    public string? Id { get; set; }
    public string? TypeId { get; set; }
    public List<string>? AllowedOrientations { get; set; }
    public List<string>? ExtraTags { get; set; }
}

internal sealed class SizeDto
{
    public int? Width { get; set; }
    public int? Depth { get; set; }
    public int? Height { get; set; }
}

internal sealed class SettingsDto
{
    public SupportDto? Support { get; set; }
    public BoundariesDto? Boundaries { get; set; }
    public GatesDto? Gates { get; set; }
    public ChunkDto? Chunk { get; set; }
}

internal sealed class SupportDto
{
    public JsonElement? MinSupportRatio { get; set; }
    public JsonElement? SupportTolerance { get; set; }
}

internal sealed class BoundariesDto
{
    public int? OverhangToleranceMm { get; set; }
    public int? HeightToleranceMm { get; set; }
}

internal sealed class GatesDto
{
    public JsonElement? PerimeterMax { get; set; }
    public JsonElement? TopDeviationMax { get; set; }
    public int? TopEpsilonMm { get; set; }
}

internal sealed class ChunkDto
{
    public long? MaxChunkVolumeMm3 { get; set; }
}
