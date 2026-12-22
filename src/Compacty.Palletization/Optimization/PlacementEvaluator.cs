using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

internal enum CandidateRejection
{
    None = 0,
    Bounds = 1,
    Height = 2,
    Overlap = 3,
    Support = 4,
    Rule = 5,
}

internal readonly record struct CandidateCheck(
    CandidateRejection Rejection,
    Box3 Box,
    long SupportArea)
{
    public bool IsAdmissible => Rejection == CandidateRejection.None;
}

/// <summary>
/// Shared admissibility checks for one candidate placement. Bounds, height, overlap and support are
/// checked geometrically; custom placement rules are evaluated through the rule contract.
/// </summary>
internal static class PlacementEvaluator
{
    public static CandidateCheck Evaluate(
        PalletSearchState state,
        ItemId itemId,
        Orientation orientation,
        Vec3 origin,
        Size3 orientedSize,
        long baseArea,
        int overhangTolerance,
        int heightTolerance,
        Ratio supportThreshold,
        bool hasSupportThreshold,
        IReadOnlyList<IPlacementRule> customRules,
        ILayoutView view,
        IRuleContext context)
    {
        var pallet = state.Pallet;
        var box = Box3.FromOriginSize(origin, orientedSize);

        if (BoxGeometry.ExceedsPalletBounds(box, pallet, overhangTolerance))
        {
            return new CandidateCheck(CandidateRejection.Bounds, box, 0);
        }

        if (BoxGeometry.ExceedsHeight(box, pallet, heightTolerance))
        {
            return new CandidateCheck(CandidateRejection.Height, box, 0);
        }

        var boxes = state.Boxes;
        for (var i = 0; i < boxes.Count; i++)
        {
            if (BoxGeometry.Overlaps(box, boxes[i].Box))
            {
                return new CandidateCheck(CandidateRejection.Overlap, box, 0);
            }
        }

        long supportedArea;
        if (box.MinZ == 0)
        {
            var dx = Math.Min(box.MaxX, pallet.Width) - Math.Max(box.MinX, 0);
            var dy = Math.Min(box.MaxY, pallet.Depth) - Math.Max(box.MinY, 0);
            supportedArea = dx > 0 && dy > 0 ? (long)dx * dy : 0;
        }
        else if (state.BoxesByTop.TryGetValue(box.MinZ, out var levelBoxes))
        {
            supportedArea = SupportGeometry.SupportArea(box, pallet, levelBoxes);
        }
        else
        {
            supportedArea = 0;
        }

        if (hasSupportThreshold &&
            (Int128)supportedArea * supportThreshold.Denominator <
            (Int128)supportThreshold.Numerator * baseArea)
        {
            return new CandidateCheck(CandidateRejection.Support, box, supportedArea);
        }

        if (customRules.Count > 0)
        {
            var proposal = new PlacementProposal(itemId, pallet.Id, orientation, origin);
            for (var i = 0; i < customRules.Count; i++)
            {
                if (!customRules[i].Evaluate(proposal, view, context).IsSatisfied)
                {
                    return new CandidateCheck(CandidateRejection.Rule, box, supportedArea);
                }
            }
        }

        return new CandidateCheck(CandidateRejection.None, box, supportedArea);
    }
}
