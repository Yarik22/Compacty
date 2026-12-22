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
/// in the original fixed input order. Unplaced items are skipped.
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

        for (var inputIndex = 0; inputIndex < problem.Items.Count; inputIndex++)
        {
            var item = problem.Items[inputIndex];
            if (!placements.TryGetValue(item.Id, out var placement))
            {
                continue;
            }

            var volume = problem.Catalog.GetSize(item.Id).Volume;
            if (currentSteps.Count > 0 && currentVolume + volume > limit)
            {
                Flush();
            }

            IReadOnlyList<InformationalNote> notes = notesByItem.TryGetValue(item.Id, out var itemNotes)
                ? new ReadOnlyCollection<InformationalNote>(itemNotes.ToList())
                : Array.Empty<InformationalNote>();

            currentSteps.Add(new PickingStep(inputIndex, item.Id, placement.PalletId, placement, notes));
            currentVolume += volume;

            // A chunk exactly at the limit is complete; an oversized item (volume > limit) always forms
            // a single-item chunk because the next positive volume would exceed the limit anyway.
            if (currentVolume >= limit)
            {
                Flush();
            }
        }

        Flush();
        return new PickingPlan(chunks, layout.Notes);
    }
}
