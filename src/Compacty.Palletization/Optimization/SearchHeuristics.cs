using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

internal readonly record struct ImbalanceKey(Int128 Numerator, Int128 Denominator);

internal enum HeuristicProfile
{
    /// <summary>Lower z, then maximum contact area, then support share, then balance.</summary>
    ContactFirst,

    /// <summary>Lower z, then support share, then contact area, then balance.</summary>
    SupportFirst,

    /// <summary>Support share first, then lower z, contact area and balance.</summary>
    SupportAboveHeight,
}

internal enum ResidualSpacePreference
{
    None,
    Smallest,
    Largest,
}

internal enum HeightPreference
{
    None,
    MinHeight,
    HeightSquareDelta,
    MaxTop,
}

/// <summary>Deterministic tie-break and orientation preferences for one portfolio run.</summary>
internal readonly record struct CandidateOrdering(
    HeightPreference Height,
    bool ReverseX,
    bool ReverseY,
    bool ReverseOrientation)
{
    public static CandidateOrdering Default { get; } =
        new(HeightPreference.None, false, false, false);
}

internal struct PlacementCandidate
{
    public int PalletIndex;
    public Orientation Orientation;
    public Vec3 Origin;
    public Box3 Box;
    public long SupportArea;
    public long BaseArea;
    public long ContactArea;
    public long ResidualSpaceVolume;
    public ImbalanceKey Imbalance;
}

internal static class SearchHeuristics
{
    /// <summary>
    /// Imbalance of occupancy shares after hypothetically adding the item volume to the chosen pallet.
    /// Every pallet participates (an empty pallet has share 0), so the local heuristic spreads items
    /// across pallets and uses all passed pallets. The final evaluation still excludes empty pallets.
    /// </summary>
    public static ImbalanceKey ComputeImbalanceAfter(PalletSearchState[] states, int chosenIndex, long addedVolume) =>
        ComputeImbalance(states, chosenIndex, addedVolume);

    public static ImbalanceKey ComputeCurrentImbalance(PalletSearchState[] states) =>
        ComputeImbalance(states, chosenIndex: -1, addedVolume: 0);

    private static ImbalanceKey ComputeImbalance(PalletSearchState[] states, int chosenIndex, long addedVolume)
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

    public static int CompareImbalance(in ImbalanceKey a, in ImbalanceKey b)
    {
        var left = a.Numerator * b.Denominator;
        var right = b.Numerator * a.Denominator;
        return left.CompareTo(right);
    }

    public static long ComputeContactArea(Box3 box, PalletSearchState state)
    {
        var pallet = state.Pallet;
        long area = 0;

        if (box.Min.X == 0) area += (long)box.Depth * box.Height;
        if (box.Max.X == pallet.Width) area += (long)box.Depth * box.Height;
        if (box.Min.Y == 0) area += (long)box.Width * box.Height;
        if (box.Max.Y == pallet.Depth) area += (long)box.Width * box.Height;
        if (box.Min.Z == 0) area += (long)box.Width * box.Depth;

        foreach (var placed in state.Boxes)
        {
            var other = placed.Box;
            if (box.Min.X == other.Max.X || box.Max.X == other.Min.X)
            {
                area += OverlapLength(box.Min.Y, box.Max.Y, other.Min.Y, other.Max.Y) *
                    OverlapLength(box.Min.Z, box.Max.Z, other.Min.Z, other.Max.Z);
            }

            if (box.Min.Y == other.Max.Y || box.Max.Y == other.Min.Y)
            {
                area += OverlapLength(box.Min.X, box.Max.X, other.Min.X, other.Max.X) *
                    OverlapLength(box.Min.Z, box.Max.Z, other.Min.Z, other.Max.Z);
            }

            if (box.Min.Z == other.Max.Z || box.Max.Z == other.Min.Z)
            {
                area += OverlapLength(box.Min.X, box.Max.X, other.Min.X, other.Max.X) *
                    OverlapLength(box.Min.Y, box.Max.Y, other.Min.Y, other.Max.Y);
            }
        }

        return area;
    }

    private static long OverlapLength(int aMin, int aMax, int bMin, int bMax) =>
        Math.Max(0, Math.Min(aMax, bMax) - Math.Max(aMin, bMin));

    public static long ComputeResidualSpaceVolume(PalletSearchState state, Box3 box)
    {
        long best = long.MaxValue;
        foreach (var space in state.EmptySpaces)
        {
            if (space.Min.X <= box.Min.X && space.Min.Y <= box.Min.Y && space.Min.Z <= box.Min.Z &&
                box.Max.X <= space.Max.X && box.Max.Y <= space.Max.Y && box.Max.Z <= space.Max.Z)
            {
                var residual = space.Volume - box.Volume;
                if (residual < best)
                {
                    best = residual;
                }
            }
        }

        return best;
    }

    public static bool IsBetterGreedy(in PlacementCandidate a, in PlacementCandidate b) =>
        IsBetterGreedy(a, b, HeuristicProfile.ContactFirst, ResidualSpacePreference.Smallest);

    public static bool IsBetterGreedy(
        in PlacementCandidate a,
        in PlacementCandidate b,
        HeuristicProfile profile) =>
        IsBetterGreedy(a, b, profile, ResidualSpacePreference.Smallest);

    /// <summary>
    /// Local heuristic with one of the supported priority profiles. Every profile uses the same
    /// deterministic bottom-left fill order (pallet, y, x, orientation) as the final tie-break.
    /// With EMS spaces tracked, <paramref name="residualPreference"/> selects a containing empty
    /// space by its residual volume after the height level.
    /// </summary>
    public static bool IsBetterGreedy(
        in PlacementCandidate a,
        in PlacementCandidate b,
        HeuristicProfile profile,
        ResidualSpacePreference residualPreference) =>
        IsBetterGreedy(a, b, profile, residualPreference, CandidateOrdering.Default);

    public static bool IsBetterGreedy(
        in PlacementCandidate a,
        in PlacementCandidate b,
        HeuristicProfile profile,
        ResidualSpacePreference residualPreference,
        in CandidateOrdering ordering)
    {
        if (profile == HeuristicProfile.SupportAboveHeight)
        {
            var support = CompareSupport(a, b);
            if (support != 0) return support > 0;

            var height = CompareHeight(a, b, ordering.Height);
            if (height != 0) return height > 0;

            if (a.Origin.Z != b.Origin.Z)
            {
                return a.Origin.Z < b.Origin.Z;
            }

            if (CompareResidualSpace(a, b, residualPreference) is { } residual)
            {
                return residual;
            }

            if (a.ContactArea != b.ContactArea)
            {
                return a.ContactArea > b.ContactArea;
            }
        }
        else
        {
            var height = CompareHeight(a, b, ordering.Height);
            if (height != 0) return height > 0;

            if (a.Origin.Z != b.Origin.Z)
            {
                return a.Origin.Z < b.Origin.Z;
            }

            if (CompareResidualSpace(a, b, residualPreference) is { } residual)
            {
                return residual;
            }

            if (profile == HeuristicProfile.ContactFirst)
            {
                if (a.ContactArea != b.ContactArea)
                {
                    return a.ContactArea > b.ContactArea;
                }

                var support = CompareSupport(a, b);
                if (support != 0) return support > 0;
            }
            else
            {
                var support = CompareSupport(a, b);
                if (support != 0) return support > 0;

                if (a.ContactArea != b.ContactArea)
                {
                    return a.ContactArea > b.ContactArea;
                }
            }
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
            return ordering.ReverseY ? a.Origin.Y > b.Origin.Y : a.Origin.Y < b.Origin.Y;
        }

        if (a.Origin.X != b.Origin.X)
        {
            return ordering.ReverseX ? a.Origin.X > b.Origin.X : a.Origin.X < b.Origin.X;
        }

        return ordering.ReverseOrientation
            ? (int)a.Orientation > (int)b.Orientation
            : (int)a.Orientation < (int)b.Orientation;
    }

    private static int CompareHeight(in PlacementCandidate a, in PlacementCandidate b, HeightPreference preference)
    {
        if (preference == HeightPreference.MinHeight)
        {
            return b.Box.Height.CompareTo(a.Box.Height);
        }

        if (preference == HeightPreference.HeightSquareDelta)
        {
            return (2L * b.Box.Min.Z + b.Box.Height).CompareTo(2L * a.Box.Min.Z + a.Box.Height);
        }

        if (preference == HeightPreference.MaxTop)
        {
            return b.Box.Max.Z.CompareTo(a.Box.Max.Z);
        }

        return 0;
    }

    private static int CompareSupport(in PlacementCandidate a, in PlacementCandidate b) =>
        ((Int128)a.SupportArea * b.BaseArea).CompareTo((Int128)b.SupportArea * a.BaseArea);

    private static bool? CompareResidualSpace(
        in PlacementCandidate a,
        in PlacementCandidate b,
        ResidualSpacePreference preference)
    {
        if (preference == ResidualSpacePreference.None || a.ResidualSpaceVolume == b.ResidualSpaceVolume)
        {
            return null;
        }

        return preference == ResidualSpacePreference.Smallest
            ? a.ResidualSpaceVolume < b.ResidualSpaceVolume
            : a.ResidualSpaceVolume > b.ResidualSpaceVolume;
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
