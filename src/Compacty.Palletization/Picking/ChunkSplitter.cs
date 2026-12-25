using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Picking;

/// <summary>
/// Splits a fixed input sequence into volume-limited picking chunks. Chunks are consecutive
/// segments; consecutive items of the same type stay together when the whole group fits into
/// the chunk limit, otherwise the group is split by volume. Shared by the picking planner and
/// the automatic optimizer so both use the same chunk boundaries.
/// </summary>
internal static class ChunkSplitter
{
    public static List<List<T>> Split<T>(
        IReadOnlyList<T> items,
        Func<T, ItemTypeId> typeId,
        Func<T, long> volume,
        long limit)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(typeId);
        ArgumentNullException.ThrowIfNull(volume);

        var chunks = new List<List<T>>();
        var current = new List<T>();
        long currentVolume = 0;

        void Flush()
        {
            if (current.Count == 0)
            {
                return;
            }

            chunks.Add(current);
            current = new List<T>();
            currentVolume = 0;
        }

        var cursor = 0;
        while (cursor < items.Count)
        {
            var groupType = typeId(items[cursor]);
            var groupEnd = cursor;
            long groupVolume = 0;
            while (groupEnd < items.Count && typeId(items[groupEnd]).Equals(groupType))
            {
                groupVolume += volume(items[groupEnd]);
                groupEnd++;
            }

            if (groupVolume <= limit)
            {
                // Keep all consecutive duplicates of one product in the same chunk when they fit;
                // start a fresh chunk before the group instead of splitting it across chunks.
                if (current.Count > 0 && currentVolume + groupVolume > limit)
                {
                    Flush();
                }

                for (var index = cursor; index < groupEnd; index++)
                {
                    current.Add(items[index]);
                    currentVolume += volume(items[index]);
                }

                if (currentVolume >= limit)
                {
                    Flush();
                }
            }
            else
            {
                // The duplicate group itself exceeds the chunk limit; fall back to splitting by volume.
                for (var index = cursor; index < groupEnd; index++)
                {
                    var itemVolume = volume(items[index]);
                    if (current.Count > 0 && currentVolume + itemVolume > limit)
                    {
                        Flush();
                    }

                    current.Add(items[index]);
                    currentVolume += itemVolume;

                    // A chunk exactly at the limit is complete; an oversized item always forms a
                    // single-item chunk because the next positive volume would exceed the limit.
                    if (currentVolume >= limit)
                    {
                        Flush();
                    }
                }
            }

            cursor = groupEnd;
        }

        Flush();
        return chunks;
    }

    /// <summary>
    /// Returns the chunk index (0-based, in fixed input order) for every item of the problem.
    /// The optimizer always considers the complete fixed sequence; unplaced items dropped later
    /// only remove entries without reordering the remaining chunk sequence.
    /// </summary>
    public static int[] GetItemChunkIndices(PalletizationProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var indices = new List<int>(problem.Items.Count);
        for (var i = 0; i < problem.Items.Count; i++)
        {
            indices.Add(i);
        }

        var chunks = Split(
            indices,
            index => problem.Items[index].TypeId,
            index => problem.Catalog.GetSize(problem.Items[index].Id).Volume,
            problem.Settings.Chunk.MaxChunkVolumeMm3);
        var result = new int[problem.Items.Count];
        for (var chunkIndex = 0; chunkIndex < chunks.Count; chunkIndex++)
        {
            foreach (var itemIndex in chunks[chunkIndex])
            {
                result[itemIndex] = chunkIndex;
            }
        }

        return result;
    }
}
