using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Compacty.Palletization.ScanPrototype;

internal sealed class PrototypeException : Exception
{
    public PrototypeException(int exitCode, string message) : base(message)
    {
        ExitCode = exitCode;
    }

    public int ExitCode { get; }
}

public sealed class PalletDefinition
{
    public string Id { get; set; } = "";
    public int Width { get; set; }
    public int Depth { get; set; }
    public int MaxHeight { get; set; }
}

public sealed class SizeDefinition
{
    public int Width { get; set; }
    public int Depth { get; set; }
    public int Height { get; set; }
}

public sealed class RequestSettings
{
    public SupportSettings Support { get; set; } = new();
    public BoundarySettings Boundaries { get; set; } = new();
    public GateSettings Gates { get; set; } = new();
    public ChunkSettings Chunk { get; set; } = new();
}

public sealed class SupportSettings
{
    public JsonElement? MinSupportRatio { get; set; }
    public JsonElement? SupportTolerance { get; set; }
}

public sealed class BoundarySettings
{
    public int OverhangToleranceMm { get; set; }
    public int HeightToleranceMm { get; set; }
}

public sealed class GateSettings
{
    public JsonElement? PerimeterMax { get; set; }
    public JsonElement? TopDeviationMax { get; set; }
    public int TopEpsilonMm { get; set; } = 50;
}

public sealed class ChunkSettings
{
    public long? MaxChunkVolumeMm3 { get; set; }
}

public sealed class CatalogProduct
{
    public string TypeId { get; set; } = "";
    public string? Name { get; set; }
    public string? Level { get; set; }
    public string? CaseTypeId { get; set; }
    public int? UnitsPerCase { get; set; }
    public string? PalletId { get; set; }
    public string? Gtin { get; set; }
    public string? Sscc { get; set; }
    public List<string>? Barcodes { get; set; } = [];
    public SizeDefinition? Size { get; set; } = new();
    public int WeightGrams { get; set; }
    public List<string>? AllowedOrientations { get; set; }
    public List<string>? Tags { get; set; }

    [JsonIgnore]
    public string NormalizedLevel { get; set; } = "case";

    [JsonIgnore]
    public List<string> Gtin14Codes { get; } = [];

    [JsonIgnore]
    public List<string> SsccCodes { get; } = [];
}

internal sealed class CatalogFile
{
    public List<PalletDefinition>? Pallets { get; set; }
    public RequestSettings? Settings { get; set; }
    public List<CatalogProduct>? Products { get; set; }
}

internal sealed class ScanCatalog
{
    private static readonly JsonSerializerOptions CatalogJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, CatalogProduct> _byGtin;
    private readonly Dictionary<string, CatalogProduct> _bySscc;
    private readonly Dictionary<string, CatalogProduct> _byOpaque;
    private readonly Dictionary<string, CatalogProduct> _byTypeId;
    private readonly Dictionary<string, List<CatalogProduct>> _casesByItemReference;

    private ScanCatalog(
        List<PalletDefinition> pallets,
        RequestSettings settings,
        List<CatalogProduct> products,
        Dictionary<string, CatalogProduct> byGtin,
        Dictionary<string, CatalogProduct> bySscc,
        Dictionary<string, CatalogProduct> byOpaque,
        Dictionary<string, CatalogProduct> byTypeId,
        Dictionary<string, List<CatalogProduct>> casesByItemReference)
    {
        Pallets = pallets;
        Settings = settings;
        Products = products;
        _byGtin = byGtin;
        _bySscc = bySscc;
        _byOpaque = byOpaque;
        _byTypeId = byTypeId;
        _casesByItemReference = casesByItemReference;
    }

    public IReadOnlyList<PalletDefinition> Pallets { get; }
    public RequestSettings Settings { get; }
    public IReadOnlyList<CatalogProduct> Products { get; }

    public bool TryGetProduct(string typeId, out CatalogProduct product)
    {
        return _byTypeId.TryGetValue(typeId, out product!);
    }

    public bool TryResolve(ParsedCode code, out CatalogProduct product)
    {
        return code.Kind switch
        {
            ParsedCodeKind.Gtin14 => _byGtin.TryGetValue(code.Value, out product!),
            ParsedCodeKind.Sscc => _bySscc.TryGetValue(code.Value, out product!),
            _ => _byOpaque.TryGetValue(code.Value, out product!),
        };
    }

    public bool TryFindCasesByItemReference(string itemReference, out IReadOnlyList<CatalogProduct> cases)
    {
        if (_casesByItemReference.TryGetValue(itemReference, out var found))
        {
            cases = found;
            return true;
        }

        cases = [];
        return false;
    }

    public static ScanCatalog Load(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PrototypeException(1, $"Cannot read catalog '{path}': {ex.Message}");
        }

        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            text = text[1..];
        }

        CatalogFile? file;
        if (text.TrimStart().StartsWith('{'))
        {
            try
            {
                file = JsonSerializer.Deserialize<CatalogFile>(text, CatalogJsonOptions);
            }
            catch (JsonException ex)
            {
                throw new PrototypeException(2, $"Invalid catalog JSON '{path}': {ex.Message}");
            }
        }
        else
        {
            file = CatalogCsv.Parse(text, path);
        }

        if (file is null)
        {
            throw new PrototypeException(2, $"Catalog '{path}' is empty.");
        }

        return Validate(file, path);
    }

    private static ScanCatalog Validate(CatalogFile file, string path)
    {
        if (file.Pallets is not { Count: > 0 })
        {
            throw new PrototypeException(2, $"Catalog '{path}': at least one pallet is required.");
        }

        var palletIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pallet in file.Pallets)
        {
            if (string.IsNullOrWhiteSpace(pallet.Id) || pallet.Width <= 0 || pallet.Depth <= 0 || pallet.MaxHeight <= 0)
            {
                throw new PrototypeException(2, $"Catalog '{path}': each pallet needs id and positive width/depth/maxHeight.");
            }

            if (!palletIds.Add(pallet.Id))
            {
                throw new PrototypeException(2, $"Catalog '{path}': duplicate pallet id '{pallet.Id}'.");
            }
        }

        if (file.Settings is null)
        {
            throw new PrototypeException(2, $"Catalog '{path}': settings are required.");
        }

        if (file.Settings.Support?.MinSupportRatio is null || file.Settings.Support.SupportTolerance is null)
        {
            throw new PrototypeException(2, $"Catalog '{path}': settings.support.minSupportRatio and supportTolerance are required.");
        }

        if (file.Settings.Boundaries is null || file.Settings.Gates is null || file.Settings.Chunk?.MaxChunkVolumeMm3 is null)
        {
            throw new PrototypeException(2, $"Catalog '{path}': settings.boundaries, gates and chunk.maxChunkVolumeMm3 are required.");
        }

        if (file.Products is not { Count: > 0 })
        {
            throw new PrototypeException(2, $"Catalog '{path}': at least one product is required.");
        }

        var typeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byGtin = new Dictionary<string, CatalogProduct>(StringComparer.Ordinal);
        var bySscc = new Dictionary<string, CatalogProduct>(StringComparer.Ordinal);
        var byOpaque = new Dictionary<string, CatalogProduct>(StringComparer.OrdinalIgnoreCase);
        var products = new List<CatalogProduct>(file.Products.Count);

        foreach (var product in file.Products)
        {
            if (string.IsNullOrWhiteSpace(product.TypeId))
            {
                throw new PrototypeException(2, $"Catalog '{path}': product typeId is required.");
            }

            if (!typeIds.Add(product.TypeId))
            {
                throw new PrototypeException(2, $"Catalog '{path}': duplicate typeId '{product.TypeId}'.");
            }

            product.Level = string.IsNullOrWhiteSpace(product.Level) ? "case" : product.Level.Trim().ToLowerInvariant();
            if (product.Level is not ("unit" or "case" or "pallet"))
            {
                throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has unsupported level '{product.Level}' (use unit, case or pallet).");
            }

            product.NormalizedLevel = product.Level;
            if (product.WeightGrams < 0)
            {
                throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has negative weightGrams.");
            }

            var size = NormalizeSize(product.Size, path, product.TypeId);
            product.Size = size;
            if (product.Level == "case" && size is null)
            {
                throw new PrototypeException(2, $"Catalog '{path}': case product '{product.TypeId}' needs positive size width/depth/height.");
            }

            product.CaseTypeId = string.IsNullOrWhiteSpace(product.CaseTypeId) ? null : product.CaseTypeId.Trim();
            product.PalletId = string.IsNullOrWhiteSpace(product.PalletId) ? null : product.PalletId.Trim();
            product.AllowedOrientations = NormalizeList(product.AllowedOrientations);
            product.Tags = NormalizeList(product.Tags);

            var rawCodes = new List<string>();
            if (!string.IsNullOrWhiteSpace(product.Gtin))
            {
                rawCodes.Add(product.Gtin.Trim());
            }

            if (!string.IsNullOrWhiteSpace(product.Sscc))
            {
                rawCodes.Add(product.Sscc.Trim());
            }

            if (product.Barcodes is not null)
            {
                foreach (var rawBarcode in product.Barcodes)
                {
                    var barcode = rawBarcode?.Trim() ?? "";
                    if (barcode.Length == 0)
                    {
                        throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has an empty barcode.");
                    }

                    rawCodes.Add(barcode);
                }
            }

            if (rawCodes.Count == 0)
            {
                throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' needs at least one code.");
            }

            foreach (var rawCode in rawCodes)
            {
                if (!Gs1Codes.TryParse(rawCode, out var parsed, out var parseError) || parsed is null)
                {
                    throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has invalid code '{rawCode}': {parseError}");
                }

                switch (parsed.Kind)
                {
                    case ParsedCodeKind.Gtin14:
                        if (byGtin.TryGetValue(parsed.Value, out var existingGtin) && !ReferenceEquals(existingGtin, product))
                        {
                            throw new PrototypeException(2, $"Catalog '{path}': GTIN-14 '{parsed.Value}' is assigned to both '{existingGtin.TypeId}' and '{product.TypeId}'.");
                        }

                        byGtin[parsed.Value] = product;
                        if (!product.Gtin14Codes.Contains(parsed.Value))
                        {
                            product.Gtin14Codes.Add(parsed.Value);
                        }

                        break;

                    case ParsedCodeKind.Sscc:
                        if (product.Level != "pallet")
                        {
                            throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}': SSCC '{parsed.Value}' is allowed only for pallet-level products.");
                        }

                        if (bySscc.TryGetValue(parsed.Value, out var existingSscc) && !ReferenceEquals(existingSscc, product))
                        {
                            throw new PrototypeException(2, $"Catalog '{path}': SSCC '{parsed.Value}' is assigned to both '{existingSscc.TypeId}' and '{product.TypeId}'.");
                        }

                        bySscc[parsed.Value] = product;
                        if (!product.SsccCodes.Contains(parsed.Value))
                        {
                            product.SsccCodes.Add(parsed.Value);
                        }

                        break;

                    default:
                        if (parsed.Value.Length == 0)
                        {
                            throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has an empty barcode.");
                        }

                        if (byOpaque.TryGetValue(parsed.Value, out var existingOpaque) && !ReferenceEquals(existingOpaque, product))
                        {
                            throw new PrototypeException(2, $"Catalog '{path}': barcode '{parsed.Value}' is assigned to both '{existingOpaque.TypeId}' and '{product.TypeId}'.");
                        }

                        byOpaque[parsed.Value] = product;
                        break;
                }
            }

            if (product.Level == "unit" && product.UnitsPerCase is <= 0)
            {
                throw new PrototypeException(2, $"Catalog '{path}': unit product '{product.TypeId}' has non-positive unitsPerCase.");
            }

            if (product.Level == "pallet")
            {
                if (product.SsccCodes.Count == 0)
                {
                    throw new PrototypeException(2, $"Catalog '{path}': pallet-level product '{product.TypeId}' needs a valid 18-digit SSCC code.");
                }

                if (product.PalletId is not null && !palletIds.Contains(product.PalletId))
                {
                    throw new PrototypeException(2, $"Catalog '{path}': pallet-level product '{product.TypeId}' references unknown palletId '{product.PalletId}'.");
                }
            }

            product.Barcodes = rawCodes;
            products.Add(product);
        }

        var byTypeId = products.ToDictionary(product => product.TypeId, StringComparer.OrdinalIgnoreCase);
        foreach (var product in products)
        {
            if (product.Level != "unit" || product.CaseTypeId is null)
            {
                continue;
            }

            if (!byTypeId.TryGetValue(product.CaseTypeId, out var caseProduct) || caseProduct.NormalizedLevel != "case")
            {
                throw new PrototypeException(2, $"Catalog '{path}': unit product '{product.TypeId}' references unknown caseTypeId '{product.CaseTypeId}'.");
            }
        }

        var casesByItemReference = new Dictionary<string, List<CatalogProduct>>(StringComparer.Ordinal);
        foreach (var product in products)
        {
            if (product.Level != "case")
            {
                continue;
            }

            foreach (var gtin in product.Gtin14Codes)
            {
                var itemReference = gtin.Substring(1, 12);
                if (!casesByItemReference.TryGetValue(itemReference, out var list))
                {
                    list = [];
                    casesByItemReference[itemReference] = list;
                }

                if (!list.Contains(product))
                {
                    list.Add(product);
                }
            }
        }

        return new ScanCatalog(
            file.Pallets,
            file.Settings,
            products,
            byGtin,
            bySscc,
            byOpaque,
            byTypeId,
            casesByItemReference);
    }

    private static SizeDefinition? NormalizeSize(SizeDefinition? size, string path, string typeId)
    {
        if (size is null || (size.Width == 0 && size.Depth == 0 && size.Height == 0))
        {
            return null;
        }

        if (size.Width <= 0 || size.Depth <= 0 || size.Height <= 0)
        {
            throw new PrototypeException(2, $"Catalog '{path}': product '{typeId}' size must have positive width/depth/height.");
        }

        return new SizeDefinition
        {
            Width = size.Width,
            Depth = size.Depth,
            Height = size.Height,
        };
    }

    private static List<string>? NormalizeList(List<string>? values)
    {
        if (values is null)
        {
            return null;
        }

        var result = new List<string>();
        foreach (var raw in values)
        {
            var value = raw?.Trim() ?? "";
            if (value.Length > 0 && !result.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(value);
            }
        }

        return result.Count > 0 ? result : null;
    }
}
