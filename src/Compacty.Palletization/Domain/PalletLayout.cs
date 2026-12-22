using System.Collections.ObjectModel;

namespace Compacty.Palletization.Domain;

public sealed class PalletLayout
{
    public PalletSpec Pallet { get; }
    public IReadOnlyList<Placement> Placements { get; }

    public int ItemCount => Placements.Count;

    public bool IsEmpty => Placements.Count == 0;

    public PalletLayout(PalletSpec pallet, IEnumerable<Placement> placements)
    {
        ArgumentNullException.ThrowIfNull(pallet);
        ArgumentNullException.ThrowIfNull(placements);

        var copy = placements.ToList();
        var seen = new HashSet<ItemId>();
        foreach (var placement in copy)
        {
            if (placement is null)
            {
                throw new ArgumentException("Placement must not be null.", nameof(placements));
            }

            if (placement.PalletId != pallet.Id)
            {
                throw new ArgumentException(
                    $"Placement of item '{placement.ItemId}' belongs to pallet '{placement.PalletId}', not '{pallet.Id}'.",
                    nameof(placements));
            }

            if (!seen.Add(placement.ItemId))
            {
                throw new ArgumentException(
                    $"Item '{placement.ItemId}' is placed more than once on pallet '{pallet.Id}'.",
                    nameof(placements));
            }
        }

        Pallet = pallet;
        Placements = new ReadOnlyCollection<Placement>(copy);
    }
}

/// <summary>
/// Complete layout: one layout per passed pallet (including empty ones), unplaced items and
/// information notes. Each instance appears at most once across all pallets and unplaced list.
/// </summary>
public sealed class FinalLayout
{
    public IReadOnlyList<PalletLayout> Pallets { get; }
    public IReadOnlyList<ItemId> Unplaced { get; }
    public IReadOnlyList<InformationalNote> Notes { get; }

    public int PlacedCount => Pallets.Sum(p => p.ItemCount);

    public FinalLayout(
        IEnumerable<PalletLayout> pallets,
        IEnumerable<ItemId> unplaced,
        IEnumerable<InformationalNote>? notes = null)
    {
        ArgumentNullException.ThrowIfNull(pallets);
        ArgumentNullException.ThrowIfNull(unplaced);

        var palletCopy = pallets.ToList();
        var palletIds = new HashSet<PalletId>();
        var placedIds = new HashSet<ItemId>();
        foreach (var palletLayout in palletCopy)
        {
            if (palletLayout is null)
            {
                throw new ArgumentException("Pallet layout must not be null.", nameof(pallets));
            }

            if (!palletIds.Add(palletLayout.Pallet.Id))
            {
                throw new ArgumentException(
                    $"Pallet '{palletLayout.Pallet.Id}' appears more than once in the layout.",
                    nameof(pallets));
            }

            foreach (var placement in palletLayout.Placements)
            {
                if (!placedIds.Add(placement.ItemId))
                {
                    throw new ArgumentException(
                        $"Item '{placement.ItemId}' is placed on more than one pallet or more than once.",
                        nameof(pallets));
                }
            }
        }

        var unplacedCopy = unplaced.ToList();
        var unplacedIds = new HashSet<ItemId>();
        foreach (var itemId in unplacedCopy)
        {
            if (string.IsNullOrWhiteSpace(itemId.Value))
            {
                throw new ArgumentException("Unplaced item identifier must not be empty.", nameof(unplaced));
            }

            if (!unplacedIds.Add(itemId))
            {
                throw new ArgumentException($"Item '{itemId}' appears more than once in the unplaced list.", nameof(unplaced));
            }

            if (placedIds.Contains(itemId))
            {
                throw new ArgumentException($"Item '{itemId}' is both placed and unplaced.", nameof(unplaced));
            }
        }

        var noteCopy = notes?.ToList() ?? new List<InformationalNote>();
        if (noteCopy.Any(n => n is null))
        {
            throw new ArgumentException("Note must not be null.", nameof(notes));
        }

        Pallets = new ReadOnlyCollection<PalletLayout>(palletCopy);
        Unplaced = new ReadOnlyCollection<ItemId>(unplacedCopy);
        Notes = new ReadOnlyCollection<InformationalNote>(noteCopy);
    }

    public IEnumerable<Placement> AllPlacements => Pallets.SelectMany(p => p.Placements);

    public bool TryFindPlacement(ItemId itemId, out Placement? placement)
    {
        foreach (var p in AllPlacements)
        {
            if (p.ItemId == itemId)
            {
                placement = p;
                return true;
            }
        }

        placement = null;
        return false;
    }
}
