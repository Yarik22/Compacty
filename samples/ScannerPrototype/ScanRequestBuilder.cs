using System.Text.Json;
using System.Text.Json.Serialization;

namespace Compacty.Palletization.ScanPrototype;

public sealed class ScanRequestDto
{
    public List<PalletDefinition> Pallets { get; set; } = [];
    public List<RequestItemTypeDto> ItemTypes { get; set; } = [];
    public List<RequestItemDto> Items { get; set; } = [];
    public RequestSettings Settings { get; set; } = new();
}

public sealed class RequestItemTypeDto
{
    public string Id { get; set; } = "";
    public SizeDefinition Size { get; set; } = new();
    public int? WeightGrams { get; set; }
    public List<string>? AllowedOrientations { get; set; }
    public List<string>? Tags { get; set; }
}

public sealed class RequestItemDto
{
    public string Id { get; set; } = "";
    public string TypeId { get; set; } = "";
}

internal sealed record ScanRequestBuildResult(
    string RequestJson,
    ScanRequestDto Request,
    int ItemCount,
    int TypeCount);

internal static class ScanRequestBuilder
{
    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    public static ScanRequestBuildResult Build(ScanCatalog catalog, IReadOnlyList<string> rawScans, bool pretty)
    {
        var unknown = new List<string>();
        var orderedTypes = new List<CatalogProduct>();
        var seenTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var items = new List<RequestItemDto>();

        foreach (var rawScan in rawScans)
        {
            var code = rawScan.Trim();
            if (code.Length == 0)
            {
                continue;
            }

            if (!catalog.TryLookup(code, out var product))
            {
                unknown.Add(code);
                continue;
            }

            if (seenTypes.Add(product.TypeId))
            {
                orderedTypes.Add(product);
            }

            var sequence = counts.TryGetValue(product.TypeId, out var current) ? current + 1 : 1;
            counts[product.TypeId] = sequence;
            items.Add(new RequestItemDto
            {
                Id = $"{product.TypeId}-{sequence:D2}",
                TypeId = product.TypeId,
            });
        }

        if (unknown.Count > 0)
        {
            var shown = string.Join(", ", unknown.Distinct(StringComparer.OrdinalIgnoreCase).Select(code => $"'{code}'"));
            throw new PrototypeException(2, $"Unknown barcode(s): {shown}. Check the catalog or use DEMO:<typeId> codes.");
        }

        if (items.Count == 0)
        {
            throw new PrototypeException(2, "No barcodes scanned.");
        }

        var request = new ScanRequestDto
        {
            Pallets = catalog.Pallets.Select(ClonePallet).ToList(),
            Settings = CloneSettings(catalog.Settings),
            Items = items,
            ItemTypes = orderedTypes.Select(product => new RequestItemTypeDto
            {
                Id = product.TypeId,
                Size = new SizeDefinition
                {
                    Width = product.Size.Width,
                    Depth = product.Size.Depth,
                    Height = product.Size.Height,
                },
                WeightGrams = product.WeightGrams > 0 ? product.WeightGrams : null,
                AllowedOrientations = product.AllowedOrientations is { Count: > 0 } ? [.. product.AllowedOrientations] : null,
                Tags = product.Tags is { Count: > 0 } ? [.. product.Tags] : null,
            }).ToList(),
        };

        var options = new JsonSerializerOptions(RequestJsonOptions) { WriteIndented = pretty };
        var json = JsonSerializer.Serialize(request, options);
        return new ScanRequestBuildResult(json, request, items.Count, orderedTypes.Count);
    }

    private static PalletDefinition ClonePallet(PalletDefinition pallet)
    {
        return new PalletDefinition
        {
            Id = pallet.Id,
            Width = pallet.Width,
            Depth = pallet.Depth,
            MaxHeight = pallet.MaxHeight,
        };
    }

    private static RequestSettings CloneSettings(RequestSettings settings)
    {
        return new RequestSettings
        {
            Support = new SupportSettings
            {
                MinSupportRatio = settings.Support.MinSupportRatio,
                SupportTolerance = settings.Support.SupportTolerance,
            },
            Boundaries = new BoundarySettings
            {
                OverhangToleranceMm = settings.Boundaries.OverhangToleranceMm,
                HeightToleranceMm = settings.Boundaries.HeightToleranceMm,
            },
            Gates = new GateSettings
            {
                PerimeterMax = settings.Gates.PerimeterMax,
                TopDeviationMax = settings.Gates.TopDeviationMax,
                TopEpsilonMm = settings.Gates.TopEpsilonMm,
            },
            Chunk = new ChunkSettings
            {
                MaxChunkVolumeMm3 = settings.Chunk.MaxChunkVolumeMm3,
            },
        };
    }
}
