using System.Collections.ObjectModel;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Picking;

public sealed record PickingStep(
    int InputIndex,
    ItemId ItemId,
    PalletId PalletId,
    Placement Placement,
    IReadOnlyList<InformationalNote> Notes);

public sealed record PickingChunk(
    int Number,
    long TotalVolumeMm3,
    IReadOnlyList<PickingStep> Steps);

/// <summary>
/// One common stream of chunks for all pallets. Chunks are continuous segments of placed items
/// in the original fixed input order. Unplaced items are skipped. Consecutive placed items of the
/// same item type (duplicates of one product) are kept together in one chunk when the whole group
/// fits into the chunk volume limit; a group larger than the limit is split by volume.
/// </summary>
public sealed class PickingPlan
{
    public IReadOnlyList<PickingChunk> Chunks { get; }
    public IReadOnlyList<InformationalNote> Notes { get; }

    public int ItemCount => Chunks.Sum(c => c.Steps.Count);

    public PickingPlan(IEnumerable<PickingChunk> chunks, IEnumerable<InformationalNote> notes)
    {
        var chunkList = chunks?.ToList() ?? throw new ArgumentNullException(nameof(chunks));
        var noteList = notes?.ToList() ?? throw new ArgumentNullException(nameof(notes));
        Chunks = new ReadOnlyCollection<PickingChunk>(chunkList);
        Notes = new ReadOnlyCollection<InformationalNote>(noteList);
    }
}

public sealed class PickingPlanner
{
    public PickingPlan Build(FinalLayout layout, PalletizationProblem problem)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(problem);

        var limit = problem.Settings.Chunk.MaxChunkVolumeMm3;
        var placements = layout.AllPlacements.ToDictionary(p => p.ItemId);

        var notesByItem = new Dictionary<ItemId, List<InformationalNote>>();
        foreach (var note in layout.Notes)
        {
            if (note.RelatedItemId is not { } itemId)
            {
                continue;
            }

            if (!notesByItem.TryGetValue(itemId, out var list))
            {
                list = new List<InformationalNote>();
                notesByItem[itemId] = list;
            }

            list.Add(note);
        }

        var chunks = new List<PickingChunk>();
        var currentSteps = new List<PickingStep>();
        long currentVolume = 0;

        void Flush()
        {
            if (currentSteps.Count == 0)
            {
                return;
            }

            chunks.Add(new PickingChunk(
                chunks.Count + 1,
                currentVolume,
                new ReadOnlyCollection<PickingStep>(currentSteps.ToList())));
            currentSteps.Clear();
            currentVolume = 0;
        }

        IReadOnlyList<InformationalNote> NotesFor(ItemId itemId) =>
            notesByItem.TryGetValue(itemId, out var itemNotes)
                ? new ReadOnlyCollection<InformationalNote>(itemNotes.ToList())
                : Array.Empty<InformationalNote>();

        PickingStep StepFor(int inputIndex, Item item, Placement placement) =>
            new(inputIndex, item.Id, placement.PalletId, placement, NotesFor(item.Id));

        var placedItems = new List<(int InputIndex, Item Item, Placement Placement)>();
        for (var inputIndex = 0; inputIndex < problem.Items.Count; inputIndex++)
        {
            var item = problem.Items[inputIndex];
            if (placements.TryGetValue(item.Id, out var placement))
            {
                placedItems.Add((inputIndex, item, placement));
            }
        }

        var cursor = 0;
        while (cursor < placedItems.Count)
        {
            var typeId = placedItems[cursor].Item.TypeId;
            var groupEnd = cursor;
            long groupVolume = 0;
            while (groupEnd < placedItems.Count && placedItems[groupEnd].Item.TypeId.Equals(typeId))
            {
                groupVolume += problem.Catalog.GetSize(placedItems[groupEnd].Item.Id).Volume;
                groupEnd++;
            }

            if (groupVolume <= limit)
            {
                // Keep all consecutive duplicates of one product in the same chunk when they fit;
                // start a fresh chunk before the group instead of splitting it across chunks.
                if (currentSteps.Count > 0 && currentVolume + groupVolume > limit)
                {
                    Flush();
                }

                for (var index = cursor; index < groupEnd; index++)
                {
                    var entry = placedItems[index];
                    currentSteps.Add(StepFor(entry.InputIndex, entry.Item, entry.Placement));
                    currentVolume += problem.Catalog.GetSize(entry.Item.Id).Volume;
                }

                if (currentVolume >= limit)
                {
                    Flush();
                }
            }
            else
            {
                // The duplicate group itself exceeds V_chunk; fall back to splitting it by volume.
                for (var index = cursor; index < groupEnd; index++)
                {
                    var entry = placedItems[index];
                    var volume = problem.Catalog.GetSize(entry.Item.Id).Volume;
                    if (currentSteps.Count > 0 && currentVolume + volume > limit)
                    {
                        Flush();
                    }

                    currentSteps.Add(StepFor(entry.InputIndex, entry.Item, entry.Placement));
                    currentVolume += volume;

                    // A chunk exactly at the limit is complete; an oversized item (volume > limit) always
                    // forms a single-item chunk because the next positive volume would exceed the limit anyway.
                    if (currentVolume >= limit)
                    {
                        Flush();
                    }
                }
            }

            cursor = groupEnd;
        }

        Flush();
        return new PickingPlan(chunks, layout.Notes);
    }
}
