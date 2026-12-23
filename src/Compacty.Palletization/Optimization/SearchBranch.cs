using Compacty.Palletization.Domain;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>Complete mutable search state of one beam branch across all pallets.</summary>
internal sealed class SearchBranch
{
    public PalletSearchState[] States { get; }
    public List<Placement> Placements { get; }
    public List<UnplacedItem> Unplaced { get; }
    public int CandidatesEvaluated { get; set; }
    public int CandidatesAccepted { get; set; }
    public long ItemsProcessed { get; set; }
    public long Sequence { get; }

    private SearchBranch(
        PalletSearchState[] states,
        List<Placement> placements,
        List<UnplacedItem> unplaced,
        int candidatesEvaluated,
        int candidatesAccepted,
        long itemsProcessed,
        long sequence)
    {
        States = states;
        Placements = placements;
        Unplaced = unplaced;
        CandidatesEvaluated = candidatesEvaluated;
        CandidatesAccepted = candidatesAccepted;
        ItemsProcessed = itemsProcessed;
        Sequence = sequence;
    }

    public static SearchBranch CreateEmpty(
        IReadOnlyList<PalletSpec> pallets,
        int overhangTolerance,
        int heightTolerance,
        bool trackEmptySpaces = false)
    {
        var states = new PalletSearchState[pallets.Count];
        for (var i = 0; i < pallets.Count; i++)
        {
            states[i] = new PalletSearchState(pallets[i], overhangTolerance, heightTolerance, trackEmptySpaces);
        }

        return new SearchBranch(
            states,
            new List<Placement>(),
            new List<UnplacedItem>(),
            candidatesEvaluated: 0,
            candidatesAccepted: 0,
            itemsProcessed: 0,
            sequence: 0);
    }

    public SearchBranch Clone(long sequence)
    {
        var states = new PalletSearchState[States.Length];
        for (var i = 0; i < states.Length; i++)
        {
            states[i] = States[i].Clone();
        }

        return new SearchBranch(
            states,
            new List<Placement>(Placements),
            new List<UnplacedItem>(Unplaced),
            CandidatesEvaluated,
            CandidatesAccepted,
            ItemsProcessed,
            sequence);
    }

    public void Apply(int palletIndex, Placement placement, PlacedBox placedBox)
    {
        States[palletIndex].Add(placedBox);
        Placements.Add(placement);
        CandidatesAccepted++;
    }
}
