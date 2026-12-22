using System.Text.Json;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    private static IReadOnlyList<PalletSpec>? ParsePallets(List<PalletDto>? dtos)
    {
        if (dtos is null)
        {
            return null;
        }

        var list = new List<PalletSpec>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i] ?? throw new HostProtocolException(ErrorInvalidRequest, $"pallets[{i}]: pallet must not be null.");
            var id = dto.Id ?? throw new HostProtocolException(ErrorInvalidRequest, $"pallets[{i}].id: required.");
            var width = dto.Width ?? throw new HostProtocolException(ErrorInvalidRequest, $"pallets[{i}].width: required.");
            var depth = dto.Depth ?? throw new HostProtocolException(ErrorInvalidRequest, $"pallets[{i}].depth: required.");
            var maxHeight = dto.MaxHeight ?? throw new HostProtocolException(ErrorInvalidRequest, $"pallets[{i}].maxHeight: required.");
            try
            {
                list.Add(new PalletSpec(new PalletId(id), width, depth, maxHeight));
            }
            catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"pallets[{i}]: {ex.Message}");
            }
        }

        return list;
    }

    private static IReadOnlyList<ItemType>? ParseItemTypes(List<ItemTypeDto>? dtos)
    {
        if (dtos is null)
        {
            return null;
        }

        var list = new List<ItemType>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i] ?? throw new HostProtocolException(ErrorInvalidRequest, $"itemTypes[{i}]: item type must not be null.");
            var id = dto.Id ?? throw new HostProtocolException(ErrorInvalidRequest, $"itemTypes[{i}].id: required.");
            if (dto.Size is null)
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"itemTypes[{i}].size: required.");
            }

            var size = ParseSize(dto.Size, $"itemTypes[{i}].size");
            var orientations = ParseOrientations(dto.AllowedOrientations, $"itemTypes[{i}].allowedOrientations");
            try
            {
                list.Add(new ItemType(new ItemTypeId(id), size, orientations, dto.Tags));
            }
            catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"itemTypes[{i}]: {ex.Message}");
            }
        }

        return list;
    }

    private static IReadOnlyList<Item>? ParseItems(List<ItemDto>? dtos)
    {
        if (dtos is null)
        {
            return null;
        }

        var list = new List<Item>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i] ?? throw new HostProtocolException(ErrorInvalidRequest, $"items[{i}]: item must not be null.");
            var id = dto.Id ?? throw new HostProtocolException(ErrorInvalidRequest, $"items[{i}].id: required.");
            var typeId = dto.TypeId ?? throw new HostProtocolException(ErrorInvalidRequest, $"items[{i}].typeId: required.");
            OrientationSet? orientations = dto.AllowedOrientations is null
                ? null
                : ParseOrientations(dto.AllowedOrientations, $"items[{i}].allowedOrientations");
            try
            {
                list.Add(new Item(new ItemId(id), new ItemTypeId(typeId), orientations, dto.ExtraTags));
            }
            catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"items[{i}]: {ex.Message}");
            }
        }

        return list;
    }

    private static Size3 ParseSize(SizeDto dto, string path)
    {
        var w = dto.Width ?? throw new HostProtocolException(ErrorInvalidRequest, $"{path}.width: required.");
        var d = dto.Depth ?? throw new HostProtocolException(ErrorInvalidRequest, $"{path}.depth: required.");
        var h = dto.Height ?? throw new HostProtocolException(ErrorInvalidRequest, $"{path}.height: required.");
        try
        {
            return new Size3(w, d, h);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: {ex.Message}");
        }
    }

    private static PalletizationSettings? ParseSettings(SettingsDto? dto)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.Support is null)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "settings.support: required.");
        }
        if (dto.Boundaries is null)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "settings.boundaries: required.");
        }
        if (dto.Gates is null)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "settings.gates: required.");
        }
        if (dto.Chunk is null)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "settings.chunk: required.");
        }

        var support = ParseSupport(dto.Support);
        var boundaries = ParseBoundaries(dto.Boundaries);
        var gates = ParseGates(dto.Gates);
        var chunk = ParseChunk(dto.Chunk);

        try
        {
            return new PalletizationSettings(support, boundaries, gates, chunk);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"settings: {ex.Message}");
        }
    }

    private static SupportSettings ParseSupport(SupportDto dto)
    {
        if (dto.MinSupportRatio is not { } minEl)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "settings.support.minSupportRatio: required.");
        }
        if (dto.SupportTolerance is not { } tolEl)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "settings.support.supportTolerance: required.");
        }

        var min = ParseRatio(minEl, "settings.support.minSupportRatio");
        var tol = ParseRatio(tolEl, "settings.support.supportTolerance");
        try
        {
            return new SupportSettings(min, tol);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"settings.support: {ex.Message}");
        }
    }

    private static BoundarySettings ParseBoundaries(BoundariesDto dto)
    {
        var overhang = dto.OverhangToleranceMm ?? throw new HostProtocolException(ErrorInvalidRequest, "settings.boundaries.overhangToleranceMm: required.");
        var height = dto.HeightToleranceMm ?? throw new HostProtocolException(ErrorInvalidRequest, "settings.boundaries.heightToleranceMm: required.");
        try
        {
            return new BoundarySettings(overhang, height);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"settings.boundaries: {ex.Message}");
        }
    }

    private static ToleranceGates ParseGates(GatesDto dto)
    {
        var perimeterMax = ParseOptionalRatio(dto.PerimeterMax, "settings.gates.perimeterMax");
        var topMax = ParseOptionalRatio(dto.TopDeviationMax, "settings.gates.topDeviationMax");
        var topEpsilon = dto.TopEpsilonMm ?? throw new HostProtocolException(ErrorInvalidRequest, "settings.gates.topEpsilonMm: required.");
        try
        {
            return new ToleranceGates(perimeterMax, topMax, topEpsilon);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"settings.gates: {ex.Message}");
        }
    }

    private static ChunkSettings ParseChunk(ChunkDto dto)
    {
        var max = dto.MaxChunkVolumeMm3 ?? throw new HostProtocolException(ErrorInvalidRequest, "settings.chunk.maxChunkVolumeMm3: required.");
        try
        {
            return new ChunkSettings(max);
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"settings.chunk: {ex.Message}");
        }
    }
}

