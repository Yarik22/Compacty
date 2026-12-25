using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Picking;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Repairs chunk-order inversions in a greedy completion layout. When a box from a later chunk
/// sits below a group of boxes from an earlier chunk and the footprints tile exactly (for example
/// one 600x400 box under four 300x200 boxes of equal height), the vertical order of the layers is
/// swapped. The top surface and all column heights stay exactly the same, while every box now
/// rests on a box from the same or an earlier chunk.
/// </summary>
internal static class SurfaceChunkRepair
{
    private sealed class Entry
    {
        public required Placement Placement { get; set; }
        public required Box3 Box { get; set; }
        public required int Chunk { get; init; }
        public required int PalletIndex { get; init; }
    }

    public static List<Placement>? TryRepair(
        PalletizationProblem problem,
        IReadOnlyList<Placement> placements,
        int[]? chunkIndices = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(placements);

        chunkIndices ??= ChunkSplitter.GetItemChunkIndices(problem);
        var chunkByItemId = new Dictionary<ItemId, int>(problem.Items.Count);
        for (var i = 0; i < problem.Items.Count; i++)
        {
            chunkByItemId[problem.Items[i].Id] = chunkIndices[i];
        }

        var palletIndexById = new Dictionary<PalletId, int>(problem.Pallets.Count);
        for (var i = 0; i < problem.Pallets.Count; i++)
        {
            palletIndexById[problem.Pallets[i].Id] = i;
        }

        var entries = new List<Entry>(placements.Count);
        foreach (var placement in placements)
        {
            if (!palletIndexById.TryGetValue(placement.PalletId, out var palletIndex))
            {
                return null;
            }

            var size = problem.Catalog.GetSize(placement.ItemId);
            var box = OrientationGeometry.Place(size, placement.Orientation, placement.Origin);
            entries.Add(new Entry
            {
                Placement = placement,
                Box = box,
                Chunk = chunkByItemId.TryGetValue(placement.ItemId, out var chunk) ? chunk : 0,
                PalletIndex = palletIndex,
            });
        }

        var maxSteps = entries.Count * 2 + 4;
        for (var step = 0; step < maxSteps; step++)
        {
            if (!TryFindInversion(entries, out var lower))
            {
                var sorted = SortBottomUp(entries, problem);
                return sorted;
            }

            if (!TrySwapLayers(entries, lower!))
            {
                return null;
            }
        }

        return TryFindInversion(entries, out _) ? null : SortBottomUp(entries, problem);
    }

    private static bool TryFindInversion(List<Entry> entries, out Entry? lower)
    {
        lower = null;
        foreach (var upper in entries)
        {
            if (upper.Box.MinZ == 0)
            {
                continue;
            }

            foreach (var candidate in entries)
            {
                if (ReferenceEquals(candidate, upper) ||
                    candidate.PalletIndex != upper.PalletIndex ||
                    candidate.Box.MaxZ != upper.Box.MinZ ||
                    candidate.Chunk <= upper.Chunk ||
                    OverlapArea(candidate.Box, upper.Box) == 0)
                {
                    continue;
                }

                lower = candidate;
                return true;
            }
        }

        return false;
    }

    private static bool TrySwapLayers(List<Entry> entries, Entry lower)
    {
        var upperLayer = new List<Entry>();
        foreach (var entry in entries)
        {
            if (ReferenceEquals(entry, lower) ||
                entry.PalletIndex != lower.PalletIndex ||
                entry.Box.MinZ != lower.Box.MaxZ ||
                OverlapArea(entry.Box, lower.Box) == 0)
            {
                continue;
            }

            upperLayer.Add(entry);
        }

        if (upperLayer.Count == 0)
        {
            return false;
        }

        var height = upperLayer[0].Box.Height;
        long upperArea = 0;
        foreach (var upper in upperLayer)
        {
            if (upper.Box.Height != height ||
                upper.Chunk > lower.Chunk ||
                !ContainsFootprint(lower.Box, upper.Box))
            {
                return false;
            }

            upperArea += (long)upper.Box.Width * upper.Box.Depth;
        }

        if (upperArea != (long)lower.Box.Width * lower.Box.Depth)
        {
            return false;
        }

        // The upper layer must be topmost; otherwise lowering it would leave boxes above
        // unsupported at their old height.
        foreach (var upper in upperLayer)
        {
            foreach (var other in entries)
            {
                if (ReferenceEquals(other, upper) ||
                    other.PalletIndex != upper.PalletIndex ||
                    other.Box.MinZ != upper.Box.MaxZ ||
                    OverlapArea(other.Box, upper.Box) == 0)
                {
                    continue;
                }

                return false;
            }
        }

        var baseZ = lower.Box.MinZ;
        foreach (var upper in upperLayer)
        {
            var newOrigin = new Vec3(upper.Placement.Origin.X, upper.Placement.Origin.Y, baseZ);
            upper.Placement = new Placement(
                upper.Placement.ItemId,
                upper.Placement.PalletId,
                upper.Placement.Orientation,
                newOrigin);
            upper.Box = new Box3(
                new Vec3(upper.Box.MinX, upper.Box.MinY, baseZ),
                new Vec3(upper.Box.MaxX, upper.Box.MaxY, baseZ + upper.Box.Height));
        }

        var lowerZ = baseZ + height;
        lower.Placement = new Placement(
            lower.Placement.ItemId,
            lower.Placement.PalletId,
            lower.Placement.Orientation,
            new Vec3(lower.Placement.Origin.X, lower.Placement.Origin.Y, lowerZ));
        lower.Box = new Box3(
            new Vec3(lower.Box.MinX, lower.Box.MinY, lowerZ),
            new Vec3(lower.Box.MaxX, lower.Box.MaxY, lowerZ + lower.Box.Height));
        return true;
    }

    private static List<Placement> SortBottomUp(List<Entry> entries, PalletizationProblem problem)
    {
        entries.Sort(static (a, b) =>
        {
            var result = a.PalletIndex.CompareTo(b.PalletIndex);
            if (result != 0) return result;
            result = a.Box.MinZ.CompareTo(b.Box.MinZ);
            if (result != 0) return result;
            result = a.Box.MinY.CompareTo(b.Box.MinY);
            if (result != 0) return result;
            result = a.Box.MinX.CompareTo(b.Box.MinX);
            if (result != 0) return result;
            return string.CompareOrdinal(a.Placement.ItemId.Value, b.Placement.ItemId.Value);
        });

        var result = new List<Placement>(entries.Count);
        foreach (var entry in entries)
        {
            result.Add(entry.Placement);
        }

        return result;
    }

    private static long OverlapArea(Box3 a, Box3 b)
    {
        var dx = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX);
        if (dx <= 0)
        {
            return 0;
        }

        var dy = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
        if (dy <= 0)
        {
            return 0;
        }

        return (long)dx * dy;
    }

    private static bool ContainsFootprint(Box3 outer, Box3 inner) =>
        outer.MinX <= inner.MinX && inner.MaxX <= outer.MaxX &&
        outer.MinY <= inner.MinY && inner.MaxY <= outer.MaxY;
}
