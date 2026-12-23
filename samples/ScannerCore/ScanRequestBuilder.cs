using System.Text.Json;
using System.Text.Json.Serialization;

namespace Compacty.Palletization.Scanner;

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

public sealed record ScannedPalletLabel(string Display, string TypeId, string? PalletId);

public sealed record ScanResolution(
    ParsedCode? Parsed,
    CatalogProduct? Product,
    ScannedPalletLabel? PalletLabel,
    string? Error);

public sealed record ScanRequestBuildResult(
    string RequestJson,
    ScanRequestDto Request,
    int ItemCount,
    int TypeCount,
    IReadOnlyList<ScannedPalletLabel> PalletLabels);

public static class ScanRequestBuilder
{
    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    public static ScanResolution ResolveScan(ScanCatalog catalog, string rawScan)
    {
        var code = rawScan.Trim();
        if (code.Length == 0)
        {
            return new ScanResolution(null, null, null, "Empty barcode.");
        }

        if (!Gs1Codes.TryParse(code, out var parsed, out var parseError) || parsed is null)
        {
            return new ScanResolution(null, null, null, $"Invalid GS1 barcode '{code}': {parseError}.");
        }

        if (!catalog.TryResolve(parsed, out var product))
        {
            return new ScanResolution(parsed, null, null, BuildUnknownCodeError(catalog, code, parsed));
        }

        switch (product.Level)
        {
            case "case":
                return new ScanResolution(parsed, product, null, null);
            case "unit":
                return new ScanResolution(parsed, product, null, BuildUnitError(catalog, code, product));
            case "pallet":
                var display = parsed.Kind == ParsedCodeKind.Sscc
                    ? $"SSCC {parsed.Value}"
                    : $"Pallet label {code}";
                return new ScanResolution(parsed, product, new ScannedPalletLabel(display, product.TypeId, product.PalletId), null);
            default:
                return new ScanResolution(parsed, product, null, $"Product '{product.TypeId}' has unsupported level '{product.Level}'.");
        }
    }

    public static ScanRequestBuildResult Build(ScanCatalog catalog, IReadOnlyList<string> rawScans, bool pretty)
    {
        var errors = new List<string>();
        var seenErrors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var orderedTypes = new List<CatalogProduct>();
        var seenTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var items = new List<RequestItemDto>();
        var palletLabels = new List<ScannedPalletLabel>();
        var seenLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddError(string message)
        {
            if (seenErrors.Add(message))
            {
                errors.Add(message);
            }
        }

        foreach (var rawScan in rawScans)
        {
            var code = rawScan.Trim();
            if (code.Length == 0)
            {
                continue;
            }

            var resolution = ResolveScan(catalog, code);
            if (resolution.Error is not null)
            {
                AddError(resolution.Error);
                continue;
            }

            if (resolution.PalletLabel is not null)
            {
                var label = resolution.PalletLabel;
                if (seenLabels.Add(label.Display + "|" + label.TypeId))
                {
                    palletLabels.Add(label);
                }

                continue;
            }

            var product = resolution.Product!;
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

        if (errors.Count > 0)
        {
            throw new PrototypeException(2, string.Join(" ", errors));
        }

        if (items.Count == 0)
        {
            var labelsHint = palletLabels.Count > 0 ? $" Pallet labels scanned: {palletLabels.Count}." : "";
            throw new PrototypeException(2, "No stackable case items scanned." + labelsHint);
        }

        var request = new ScanRequestDto
        {
            Pallets = catalog.Pallets.Select(ClonePallet).ToList(),
            Settings = CloneSettings(catalog.Settings),
            Items = items,
            ItemTypes = orderedTypes.Select(product =>
            {
                var size = product.Size!;
                return new RequestItemTypeDto
                {
                    Id = product.TypeId,
                    Size = new SizeDefinition
                    {
                        Width = size.Width,
                        Depth = size.Depth,
                        Height = size.Height,
                    },
                    WeightGrams = product.WeightGrams > 0 ? product.WeightGrams : null,
                    AllowedOrientations = product.AllowedOrientations is { Count: > 0 } ? [.. product.AllowedOrientations] : null,
                    Tags = product.Tags is { Count: > 0 } ? [.. product.Tags] : null,
                };
            }).ToList(),
        };

        var options = new JsonSerializerOptions(RequestJsonOptions) { WriteIndented = pretty };
        var json = JsonSerializer.Serialize(request, options);
        return new ScanRequestBuildResult(json, request, items.Count, orderedTypes.Count, palletLabels);
    }

    private static string BuildUnitError(ScanCatalog catalog, string code, CatalogProduct product)
    {
        var hint = "";
        if (product.CaseTypeId is not null &&
            catalog.TryGetProduct(product.CaseTypeId, out var caseProduct))
        {
            var caseGtin = FirstCode(caseProduct);
            hint = $" Use case '{caseProduct.TypeId}' GTIN-14 '{caseGtin}'.";
        }

        return $"Barcode '{code}' is a retail unit '{product.TypeId}' (not stackable).{hint}";
    }

    private static string BuildUnknownCodeError(ScanCatalog catalog, string code, ParsedCode parsed)
    {
        switch (parsed.Kind)
        {
            case ParsedCodeKind.Gtin14:
                if (catalog.TryFindCasesByItemReference(parsed.ItemReference, out var cases) && cases.Count > 0)
                {
                    var caseProduct = cases[0];
                    var caseGtin = FirstCode(caseProduct);
                    var scanned = parsed.Raw == parsed.Value
                        ? $"GTIN-14 '{parsed.Value}'"
                        : $"code '{code}' (GTIN-14 '{parsed.Value}', EAN-13 '{parsed.Gtin13}')";
                    return $"{scanned} is not a case code in catalog; item reference belongs to case '{caseProduct.TypeId}' (GTIN-14 '{caseGtin}'). Scan the case GTIN-14.";
                }

                return $"Unknown GTIN-14 '{parsed.Value}' (scanned '{code}').";

            case ParsedCodeKind.Sscc:
                return $"Unknown SSCC '{parsed.Value}' (scanned '{code}').";

            default:
                return $"Unknown barcode '{code}'. Check the catalog or use DEMO:<typeId> codes.";
        }
    }

    private static string FirstCode(CatalogProduct product)
    {
        return product.Gtin14Codes.Count > 0
            ? product.Gtin14Codes[0]
            : product.Barcodes?.FirstOrDefault() ?? "?";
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
