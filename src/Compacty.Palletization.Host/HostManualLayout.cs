using System.Text.Json;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Host;

internal sealed class ManualLayoutDto
{
    public List<ManualPlacementDto>? Placements { get; set; }
    public List<string>? Unplaced { get; set; }
}

internal sealed class ManualPlacementDto
{
    public string? ItemId { get; set; }
    public string? PalletId { get; set; }
    public string? Orientation { get; set; }
    public ManualVec3Dto? Origin { get; set; }
}

internal sealed class ManualVec3Dto
{
    public int? X { get; set; }
    public int? Y { get; set; }
    public int? Z { get; set; }
}

public static partial class HostContract
{
    /// <summary>
    /// Evaluates a manually supplied layout (placements + unplaced ids) against the request without
    /// running an optimizer. Returns the same response envelope as <see cref="SolveToJson"/>.
    /// </summary>
    public static string EvaluateLayoutToJson(
        string requestJson,
        string layoutJson,
        bool indented = false)
    {
        try
        {
            var request = ParseRequest(requestJson);
            if (request.Pallets is null ||
                request.ItemTypes is null ||
                request.Items is null ||
                request.Settings is null)
            {
                throw new HostProtocolException(
                    ErrorInvalidRequest,
                    "Manual layout evaluation requires pallets, itemTypes, items and settings.");
            }

            var layout = JsonSerializer.Deserialize<ManualLayoutDto>(layoutJson, InputOptions)
                ?? throw new HostProtocolException(ErrorInvalidRequest, "Layout JSON must not be null.");
            var placements = ParseManualPlacements(layout.Placements);
            var unplaced = ParseManualUnplaced(layout.Unplaced);
            var result = new PalletizationEngine().EvaluateLayout(request, placements, unplaced);
            var lookup = BuildItemLookup(request);
            return JsonSerializer.Serialize(
                MapResult(result, lookup, optimizer: null),
                indented ? PrettyOutputOptions : OutputOptions);
        }
        catch (HostProtocolException ex)
        {
            return ProtocolErrorJson(ex.Code, ex.Message, indented);
        }
        catch (JsonException ex)
        {
            return ProtocolErrorJson(ErrorInvalidJson, ex.Message, indented);
        }
        catch (ArgumentException ex)
        {
            return ProtocolErrorJson(ErrorInvalidRequest, ex.Message, indented);
        }
        catch (Exception ex)
        {
            return ProtocolErrorJson(ErrorInternal, ex.Message, indented);
        }
    }

    private static List<Placement> ParseManualPlacements(List<ManualPlacementDto>? dtos)
    {
        var result = new List<Placement>();
        if (dtos is null)
        {
            return result;
        }

        for (var i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i] ??
                throw new HostProtocolException(ErrorInvalidRequest, $"placements[{i}]: placement must not be null.");
            if (string.IsNullOrWhiteSpace(dto.ItemId))
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"placements[{i}].itemId: required.");
            }

            if (string.IsNullOrWhiteSpace(dto.PalletId))
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"placements[{i}].palletId: required.");
            }

            if (dto.Origin is null ||
                dto.Origin.X is null ||
                dto.Origin.Y is null ||
                dto.Origin.Z is null)
            {
                throw new HostProtocolException(
                    ErrorInvalidRequest,
                    $"placements[{i}].origin: x, y and z are required.");
            }

            var orientation = ParseOrientation(dto.Orientation, $"placements[{i}].orientation");
            result.Add(new Placement(
                new ItemId(dto.ItemId),
                new PalletId(dto.PalletId),
                orientation,
                new Vec3(dto.Origin.X.Value, dto.Origin.Y.Value, dto.Origin.Z.Value)));
        }

        return result;
    }

    private static List<ItemId> ParseManualUnplaced(List<string>? ids)
    {
        var result = new List<ItemId>();
        if (ids is null)
        {
            return result;
        }

        for (var i = 0; i < ids.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(ids[i]))
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"unplaced[{i}]: item id must not be empty.");
            }

            result.Add(new ItemId(ids[i]));
        }

        return result;
    }
}
