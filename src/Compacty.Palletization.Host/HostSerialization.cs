using System.Text.Json;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    /// <summary>
    /// Serializes a request to the JSON input format; round-trips through <see cref="BuildRequest"/>.
    /// Custom <see cref="PalletizationRequest.Rules"/> are not serialized: the JSON contract always
    /// uses the default <see cref="RuleSet"/>. A null <c>Pallets</c> list is omitted so the engine
    /// falls back to the default pallet.
    /// </summary>
    public static string SerializeRequest(PalletizationRequest request, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dto = new SolveRequestDto();

        if (request.Pallets is not null)
        {
            dto.Pallets = request.Pallets
                .Where(p => p is not null)
                .Select(p => new PalletDto
                {
                    Id = p.Id.Value,
                    Width = p.Width,
                    Depth = p.Depth,
                    MaxHeight = p.MaxHeight,
                })
                .ToList();
        }

        if (request.ItemTypes is not null)
        {
            dto.ItemTypes = request.ItemTypes
                .Where(t => t is not null)
                .Select(t => new ItemTypeDto
                {
                    Id = t.Id.Value,
                    Size = new SizeDto { Width = t.Size.Width, Depth = t.Size.Depth, Height = t.Size.Height },
                    AllowedOrientations = OrientationsToNames(t.AllowedOrientations),
                    Tags = t.Tags.Count == 0 ? null : t.Tags.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                })
                .ToList();
        }

        if (request.Items is not null)
        {
            dto.Items = request.Items
                .Where(i => i is not null)
                .Select(i => new ItemDto
                {
                    Id = i.Id.Value,
                    TypeId = i.TypeId.Value,
                    AllowedOrientations = i.AllowedOrientationsOverride is { } o ? OrientationsToNames(o) : null,
                    ExtraTags = i.ExtraTags.Count == 0 ? null : i.ExtraTags.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                })
                .ToList();
        }

        if (request.Settings is not null)
        {
            var s = request.Settings;
            dto.Settings = new SettingsDto
            {
                Support = new SupportDto
                {
                    MinSupportRatio = JsonSerializer.SerializeToElement(s.Support.MinSupportRatio.ToString()),
                    SupportTolerance = JsonSerializer.SerializeToElement(s.Support.SupportTolerance.ToString()),
                },
                Boundaries = new BoundariesDto
                {
                    OverhangToleranceMm = s.Boundaries.OverhangToleranceMm,
                    HeightToleranceMm = s.Boundaries.HeightToleranceMm,
                },
                Gates = new GatesDto
                {
                    PerimeterMax = RatioElement(s.Gates.PerimeterMax),
                    TopDeviationMax = RatioElement(s.Gates.TopDeviationMax),
                    TopEpsilonMm = s.Gates.TopEpsilonMm,
                },
                Chunk = new ChunkDto
                {
                    MaxChunkVolumeMm3 = s.Chunk.MaxChunkVolumeMm3,
                },
            };
        }

        return JsonSerializer.Serialize(dto, indented ? PrettyOutputOptions : OutputOptions);
    }

    private static List<string>? OrientationsToNames(OrientationSet set) =>
        set.Equals(OrientationSet.All) ? null : set.Items.Select(o => o.ToString()).ToList();

    private static JsonElement? RatioElement(Ratio? ratio) =>
        ratio is { } r ? JsonSerializer.SerializeToElement(r.ToString()) : null;
}
