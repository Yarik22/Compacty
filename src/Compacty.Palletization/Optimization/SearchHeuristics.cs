using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

internal readonly record struct ImbalanceKey(Int128 Numerator, Int128 Denominator);

internal struct PlacementCandidate
{
    public int PalletIndex;
    public Orientation Orientation;
    public Vec3 Origin;
    public Box3 Box;
    public long SupportArea;
    public long BaseArea;
    public ImbalanceKey Imbalance;
}

internal static class SearchHeuristics
{
    /// <summary>
    /// Imbalance of occupancy shares after hypothetically adding the item volume to the chosen pallet.
    /// Every pallet participates (an empty pallet has share 0), so the local heuristic spreads items
    /// across pallets and uses all passed pallets. The final evaluation still excludes empty pallets.
    /// </summary>
    public static ImbalanceKey ComputeImbalanceAfter(PalletSearchState[] states, int chosenIndex, long addedVolume)
    {
        var firstVolume = states[0].OccupiedVolume + (chosenIndex == 0 ? addedVolume : 0);
        var firstPalletVolume = states[0].Pallet.PalletVolume;
        long maxV = firstVolume, maxP = firstPalletVolume;
        long minV = firstVolume, minP = firstPalletVolume;

        for (var k = 1; k < states.Length; k++)
        {
            var volume = states[k].OccupiedVolume + (chosenIndex == k ? addedVolume : 0);
            var palletVolume = states[k].Pallet.PalletVolume;

            if ((Int128)volume * maxP > (Int128)maxV * palletVolume)
            {
                maxV = volume;
                maxP = palletVolume;
            }

            if ((Int128)volume * minP < (Int128)minV * palletVolume)
            {
                minV = volume;
                minP = palletVolume;
            }
        }

        var numerator = (Int128)maxV * minP - (Int128)minV * maxP;
        var denominator = (Int128)maxP * minP;
        return new ImbalanceKey(numerator, denominator);
    }

    public static ImbalanceKey ComputeCurrentImbalance(PalletSearchState[] states)
    {
        var firstVolume = states[0].OccupiedVolume;
        var firstPalletVolume = states[0].Pallet.PalletVolume;
        long maxV = firstVolume, maxP = firstPalletVolume;
        long minV = firstVolume, minP = firstPalletVolume;

        for (var k = 1; k < states.Length; k++)
        {
            var volume = states[k].OccupiedVolume;
            var palletVolume = states[k].Pallet.PalletVolume;

            if ((Int128)volume * maxP > (Int128)maxV * palletVolume)
            {
                maxV = volume;
                maxP = palletVolume;
            }

            if ((Int128)volume * minP < (Int128)minV * palletVolume)
            {
                minV = volume;
                minP = palletVolume;
            }
        }

        var numerator = (Int128)maxV * minP - (Int128)minV * maxP;
        var denominator = (Int128)maxP * minP;
        return new ImbalanceKey(numerator, denominator);
    }

    public static int CompareImbalance(in ImbalanceKey a, in ImbalanceKey b)
    {
        var left = a.Numerator * b.Denominator;
        var right = b.Numerator * a.Denominator;
        return left.CompareTo(right);
    }

    /// <summary>
    /// Local heuristic: larger support share, lower z, lower pallet imbalance after placement,
    /// then deterministic bottom-left fill order by pallet, y, x and orientation.
    /// </summary>
    public static bool IsBetterGreedy(in PlacementCandidate a, in PlacementCandidate b)
    {
        var supportComparison = ((Int128)a.SupportArea * b.BaseArea).CompareTo((Int128)b.SupportArea * a.BaseArea);
        if (supportComparison != 0)
        {
            return supportComparison > 0;
        }

        if (a.Origin.Z != b.Origin.Z)
        {
            return a.Origin.Z < b.Origin.Z;
        }

        var imbalanceComparison = CompareImbalance(a.Imbalance, b.Imbalance);
        if (imbalanceComparison != 0)
        {
            return imbalanceComparison < 0;
        }

        if (a.PalletIndex != b.PalletIndex)
        {
            return a.PalletIndex < b.PalletIndex;
        }

        if (a.Origin.Y != b.Origin.Y)
        {
            return a.Origin.Y < b.Origin.Y;
        }

        if (a.Origin.X != b.Origin.X)
        {
            return a.Origin.X < b.Origin.X;
        }

        return (int)a.Orientation < (int)b.Orientation;
    }
}

internal sealed class SearchLayoutView : ILayoutView
{
    private readonly IReadOnlyList<Placement> _placements;
    private readonly PalletSearchState[] _states;

    public IReadOnlyList<Placement> Placements => _placements;

    public SearchLayoutView(IReadOnlyList<Placement> placements, PalletSearchState[] states)
    {
        _placements = placements;
        _states = states;
    }

    public IReadOnlyList<PlacedBox> GetPlacedBoxes(PalletId palletId)
    {
        foreach (var state in _states)
        {
            if (state.Pallet.Id == palletId)
            {
                return state.Boxes;
            }
        }

        return Array.Empty<PlacedBox>();
    }
}
