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
    public List<string> Barcodes { get; set; } = [];
    public SizeDefinition Size { get; set; } = new();
    public int WeightGrams { get; set; }
    public List<string>? AllowedOrientations { get; set; }
    public List<string>? Tags { get; set; }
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

    private readonly Dictionary<string, CatalogProduct> _byBarcode;

    private ScanCatalog(
        List<PalletDefinition> pallets,
        RequestSettings settings,
        List<CatalogProduct> products,
        Dictionary<string, CatalogProduct> byBarcode)
    {
        Pallets = pallets;
        Settings = settings;
        Products = products;
        _byBarcode = byBarcode;
    }

    public IReadOnlyList<PalletDefinition> Pallets { get; }
    public RequestSettings Settings { get; }
    public IReadOnlyList<CatalogProduct> Products { get; }

    public bool TryLookup(string barcode, out CatalogProduct product)
    {
        return _byBarcode.TryGetValue(barcode, out product!);
    }

    public static ScanCatalog Load(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PrototypeException(1, $"Cannot read catalog '{path}': {ex.Message}");
        }

        CatalogFile? file;
        try
        {
            file = JsonSerializer.Deserialize<CatalogFile>(json, CatalogJsonOptions);
        }
        catch (JsonException ex)
        {
            throw new PrototypeException(2, $"Invalid catalog JSON '{path}': {ex.Message}");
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
        var byBarcode = new Dictionary<string, CatalogProduct>(StringComparer.OrdinalIgnoreCase);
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

            if (product.Size is null || product.Size.Width <= 0 || product.Size.Depth <= 0 || product.Size.Height <= 0)
            {
                throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' needs positive size width/depth/height.");
            }

            if (product.WeightGrams < 0)
            {
                throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has negative weightGrams.");
            }

            if (product.Barcodes is not { Count: > 0 })
            {
                throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' needs at least one barcode.");
            }

            var normalizedBarcodes = new List<string>(product.Barcodes.Count);
            foreach (var rawBarcode in product.Barcodes)
            {
                var barcode = rawBarcode?.Trim() ?? "";
                if (barcode.Length == 0)
                {
                    throw new PrototypeException(2, $"Catalog '{path}': product '{product.TypeId}' has an empty barcode.");
                }

                if (!byBarcode.TryAdd(barcode, product))
                {
                    throw new PrototypeException(2, $"Catalog '{path}': barcode '{barcode}' is assigned more than once.");
                }

                normalizedBarcodes.Add(barcode);
            }

            if (product.AllowedOrientations is { Count: 0 })
            {
                product.AllowedOrientations = null;
            }

            if (product.Tags is { Count: 0 })
            {
                product.Tags = null;
            }

            product.Barcodes = normalizedBarcodes;
            products.Add(product);
        }

        return new ScanCatalog(file.Pallets, file.Settings, products, byBarcode);
    }
}
