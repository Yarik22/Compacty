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

        IReadOnlyList<InformationalNote> NotesFor(ItemId itemId) =>
            notesByItem.TryGetValue(itemId, out var itemNotes)
                ? new ReadOnlyCollection<InformationalNote>(itemNotes.ToList())
                : Array.Empty<InformationalNote>();

        var placedItems = new List<(int InputIndex, Item Item, Placement Placement)>();
        for (var inputIndex = 0; inputIndex < problem.Items.Count; inputIndex++)
        {
            var item = problem.Items[inputIndex];
            if (placements.TryGetValue(item.Id, out var placement))
            {
                placedItems.Add((inputIndex, item, placement));
            }
        }

        var split = ChunkSplitter.Split(
            placedItems,
            entry => entry.Item.TypeId,
            entry => problem.Catalog.GetSize(entry.Item.Id).Volume,
            limit);
        var chunks = new List<PickingChunk>(split.Count);
        foreach (var group in split)
        {
            var steps = new List<PickingStep>(group.Count);
            long volume = 0;
            foreach (var entry in group)
            {
                steps.Add(new PickingStep(
                    entry.InputIndex,
                    entry.Item.Id,
                    entry.Placement.PalletId,
                    entry.Placement,
                    NotesFor(entry.Item.Id)));
                volume += problem.Catalog.GetSize(entry.Item.Id).Volume;
            }

            chunks.Add(new PickingChunk(
                chunks.Count + 1,
                volume,
                new ReadOnlyCollection<PickingStep>(steps)));
        }

        return new PickingPlan(chunks, layout.Notes);
    }
}
