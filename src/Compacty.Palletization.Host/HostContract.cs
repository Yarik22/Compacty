using System.Text.Encodings.Web;
using System.Text.Json;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    public const string ErrorInvalidJson = "InvalidJson";
    public const string ErrorInvalidRequest = "InvalidRequest";
    public const string ErrorInternal = "InternalError";

    private static readonly string[] OrientationNames = Enum.GetNames<Orientation>();

    private static readonly JsonSerializerOptions InputOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions OutputOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    private static readonly JsonSerializerOptions PrettyOutputOptions = new(OutputOptions)
    {
        WriteIndented = true,
    };

    /// <summary>
    /// Builds a <see cref="PalletizationRequest"/> from JSON request text without solving it.
    /// Throws <see cref="HostProtocolException"/> on protocol errors (invalid JSON shape, unknown
    /// orientation, unparsable ratio, ...). Missing top-level fields pass through as null so the
    /// engine can report its canonical <c>InvalidInput</c> codes.
    /// </summary>
    public static PalletizationRequest BuildRequest(string requestJson)
    {
        ArgumentNullException.ThrowIfNull(requestJson);
        try
        {
            return ParseRequest(requestJson);
        }
        catch (JsonException ex)
        {
            throw new HostProtocolException(ErrorInvalidJson, ex.Message);
        }
    }

    public static string SolveToJson(
        string requestJson,
        bool indented = false,
        IPlacementOptimizer? optimizer = null)
    {
        var selectedOptimizer = optimizer ?? new BeamSearchOptimizer();
        return RunContract(
            () =>
            {
                var request = ParseRequest(requestJson);
                var lookup = BuildItemLookup(request);
                var engine = new PalletizationEngine(selectedOptimizer);
                var result = engine.Solve(request);
                return JsonSerializer.Serialize(
                    MapResult(result, lookup, selectedOptimizer),
                    indented ? PrettyOutputOptions : OutputOptions);
            },
            indented,
            mapArgumentErrors: false);
    }

    private static string RunContract(Func<string> action, bool indented, bool mapArgumentErrors)
    {
        try
        {
            return action();
        }
        catch (HostProtocolException ex)
        {
            return ProtocolErrorJson(ex.Code, ex.Message, indented);
        }
        catch (JsonException ex)
        {
            return ProtocolErrorJson(ErrorInvalidJson, ex.Message, indented);
        }
        catch (ArgumentException ex) when (mapArgumentErrors)
        {
            return ProtocolErrorJson(ErrorInvalidRequest, ex.Message, indented);
        }
        catch (Exception ex)
        {
            return ProtocolErrorJson(ErrorInternal, ex.Message, indented);
        }
    }

    internal static string ProtocolErrorJson(string code, string message, bool indented = false)
    {
        return JsonSerializer.Serialize(
            new
            {
                ok = false,
                error = new { code, message },
                status = (string?)null,
                finalLayout = (object?)null,
                evaluation = (object?)null,
                unplaced = (object?)null,
                inputErrors = (object?)null,
                diagnostics = (object?)null,
                pickingPlan = (object?)null,
            },
            indented ? PrettyOutputOptions : OutputOptions);
    }

    private static PalletizationRequest ParseRequest(string requestJson)
    {
        var dto = JsonSerializer.Deserialize<SolveRequestDto>(requestJson, InputOptions);

        if (dto is null)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "Request JSON must not be null.");
        }

        var pallets = ParsePallets(dto.Pallets);
        var itemTypes = ParseItemTypes(dto.ItemTypes);
        var items = ParseItems(dto.Items);
        var settings = ParseSettings(dto.Settings);

        // Pass nulls through when missing so engine returns canonical InvalidInput codes.
        return new PalletizationRequest(
            itemTypes: itemTypes!,
            items: items!,
            settings: settings!,
            pallets: pallets,
            rules: null);
    }

    private static Dictionary<string, (string TypeId, Size3 Size)> BuildItemLookup(PalletizationRequest request)
    {
        var lookup = new Dictionary<string, (string, Size3)>(StringComparer.Ordinal);
        if (request.ItemTypes is null || request.Items is null)
        {
            return lookup;
        }

        var types = new Dictionary<string, Size3>(StringComparer.Ordinal);
        foreach (var t in request.ItemTypes)
        {
            if (t is null) continue;
            types[t.Id.Value] = t.Size;
        }

        foreach (var item in request.Items)
        {
            if (item is null) continue;
            if (types.TryGetValue(item.TypeId.Value, out var size))
            {
                lookup[item.Id.Value] = (item.TypeId.Value, size);
            }
        }

        return lookup;
    }
}
