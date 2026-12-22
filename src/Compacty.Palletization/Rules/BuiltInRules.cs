using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;

namespace Compacty.Palletization.Rules;

public sealed class OrientationRule : IPlacementRule
{
    public const string RuleId = "orientation";
    public const string FailureCode = "OrientationNotAllowed";

    public string Id => RuleId;

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(context);

        var allowed = context.Catalog.GetAllowedOrientations(proposal.ItemId);
        if (!allowed.Contains(proposal.Orientation))
        {
            return RuleResult.Fail(
                FailureCode,
                $"Orientation {proposal.Orientation} is not allowed for item '{proposal.ItemId}'.");
        }

        return RuleResult.Ok;
    }
}

public sealed class SupportRule : IPlacementRule
{
    public const string RuleId = "support";
    public const string FailureCode = "SupportBelowThreshold";

    public string Id => RuleId;

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);

        var pallet = context.Problem.Pallets.FirstOrDefault(p => p.Id == proposal.PalletId);
        if (pallet is null)
        {
            return RuleResult.Fail("UnknownPallet", $"Pallet '{proposal.PalletId}' does not exist.");
        }

        var size = context.Catalog.GetSize(proposal.ItemId);
        var baseBox = OrientationGeometry.Place(size, proposal.Orientation, proposal.Origin);
        var placedBoxes = layout
            .GetPlacedBoxes(proposal.PalletId)
            .Where(pb => pb.ItemId != proposal.ItemId)
            .Select(pb => pb.Box);

        var baseArea = (long)baseBox.Width * baseBox.Depth;
        var supportedArea = SupportGeometry.SupportArea(baseBox, pallet, placedBoxes);
        var threshold = context.Settings.Support.EffectiveThreshold;

        // supported / base >= threshold.Numerator / threshold.Denominator, without division.
        var left = (Int128)supportedArea * threshold.Denominator;
        var right = (Int128)threshold.Numerator * baseArea;
        if (left < right)
        {
            var actual = baseArea > 0 ? Ratio.Create(supportedArea, baseArea) : Ratio.Zero;
            return RuleResult.Fail(
                FailureCode,
                $"Support of item '{proposal.ItemId}' is {actual} (supported {supportedArea} of {baseArea} mm2), required {threshold}.");
        }

        return RuleResult.Ok;
    }
}

internal static class TaggedRuleHelpers
{
    public static bool HasTag(ItemId itemId, string tag, IRuleContext context)
    {
        var item = context.Catalog.GetItem(itemId);
        var type = context.Catalog.GetType(item.TypeId);
        return type.HasTag(tag) || item.ExtraTags.Contains(tag);
    }

    public static bool HasDirectTopOverlap(Box3 baseBox, Box3 supportBox)
    {
        if (supportBox.Max.Z != baseBox.Min.Z)
        {
            return false;
        }

        var overlapX = Math.Min(baseBox.Max.X, supportBox.Max.X) - Math.Max(baseBox.Min.X, supportBox.Min.X);
        var overlapY = Math.Min(baseBox.Max.Y, supportBox.Max.Y) - Math.Max(baseBox.Min.Y, supportBox.Min.Y);
        return overlapX > 0 && overlapY > 0;
    }
}

/// <summary>
/// Rejects placing an item on top of any item that has the configured tag on its type or instance
/// (for example, food must stay on top: nothing can be stacked above it).
/// The proposed base must not overlap in X/Y with the top face of a tagged box at the same z;
/// side contact and edge-only touching remain allowed.
/// </summary>
public sealed class NoStackOnTaggedRule : IPlacementRule
{
    public const string RuleId = "no-stack-on-tagged";
    public const string FailureCode = "StackOnTaggedItem";
    public const string DefaultTag = "food";

    private readonly string _tag;

    public string Id => RuleId;
    public string RequiredTag => _tag;

    public NoStackOnTaggedRule(string requiredTag = DefaultTag)
    {
        if (string.IsNullOrWhiteSpace(requiredTag))
        {
            throw new ArgumentException("Required tag must not be empty.", nameof(requiredTag));
        }

        _tag = requiredTag;
    }

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);

        var size = context.Catalog.GetSize(proposal.ItemId);
        var baseBox = OrientationGeometry.Place(size, proposal.Orientation, proposal.Origin);

        foreach (var placed in layout.GetPlacedBoxes(proposal.PalletId))
        {
            if (placed.ItemId == proposal.ItemId)
            {
                continue;
            }

            if (!TaggedRuleHelpers.HasTag(placed.ItemId, _tag, context))
            {
                continue;
            }

            if (TaggedRuleHelpers.HasDirectTopOverlap(baseBox, placed.Box))
            {
                return RuleResult.Fail(
                    FailureCode,
                    $"Item '{proposal.ItemId}' cannot be placed on top of tagged item '{placed.ItemId}' (tag '{_tag}').");
            }
        }

        return RuleResult.Ok;
    }
}

/// <summary>
/// Rejects stacking an item on top of another item with the same configured tag
/// (for example, a water pack cannot be stacked on another water pack). Other items may still be
/// placed on top of tagged items. Only direct top/bottom contact with positive X/Y overlap is checked.
/// </summary>
public sealed class NoStackOnSameTagRule : IPlacementRule
{
    public const string RuleId = "no-stack-on-same-tag";
    public const string FailureCode = "StackOnSameTag";
    public const string DefaultTag = "water";

    private readonly string _tag;

    public string Id => RuleId;
    public string RequiredTag => _tag;

    public NoStackOnSameTagRule(string requiredTag = DefaultTag)
    {
        if (string.IsNullOrWhiteSpace(requiredTag))
        {
            throw new ArgumentException("Required tag must not be empty.", nameof(requiredTag));
        }

        _tag = requiredTag;
    }

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);

        if (!TaggedRuleHelpers.HasTag(proposal.ItemId, _tag, context))
        {
            return RuleResult.Ok;
        }

        var size = context.Catalog.GetSize(proposal.ItemId);
        var baseBox = OrientationGeometry.Place(size, proposal.Orientation, proposal.Origin);

        foreach (var placed in layout.GetPlacedBoxes(proposal.PalletId))
        {
            if (placed.ItemId == proposal.ItemId)
            {
                continue;
            }

            if (!TaggedRuleHelpers.HasTag(placed.ItemId, _tag, context))
            {
                continue;
            }

            if (TaggedRuleHelpers.HasDirectTopOverlap(baseBox, placed.Box))
            {
                return RuleResult.Fail(
                    FailureCode,
                    $"Item '{proposal.ItemId}' cannot be stacked on another item with tag '{_tag}' ('{placed.ItemId}').");
            }
        }

        return RuleResult.Ok;
    }
}

/// <summary>
/// Rejects non-upright orientations for items carrying the configured tag (for example, fragile
/// items may only stay upright and rotate in the horizontal plane: WDH or DWH).
/// </summary>
public sealed class UprightTaggedOrientationRule : IPlacementRule
{
    public const string RuleId = "upright-tagged";
    public const string FailureCode = "OrientationNotUpright";
    public const string DefaultTag = "fragile";

    private readonly string _tag;

    public string Id => RuleId;
    public string RequiredTag => _tag;

    public UprightTaggedOrientationRule(string requiredTag = DefaultTag)
    {
        if (string.IsNullOrWhiteSpace(requiredTag))
        {
            throw new ArgumentException("Required tag must not be empty.", nameof(requiredTag));
        }

        _tag = requiredTag;
    }

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);

        if (!TaggedRuleHelpers.HasTag(proposal.ItemId, _tag, context))
        {
            return RuleResult.Ok;
        }

        if (proposal.Orientation is Orientation.WDH or Orientation.DWH)
        {
            return RuleResult.Ok;
        }

        return RuleResult.Fail(
            FailureCode,
            $"Item '{proposal.ItemId}' with tag '{_tag}' must stay upright (WDH or DWH); " +
            $"orientation {proposal.Orientation} is not allowed.");
    }
}

/// <summary>
/// Generates an informational "pad" note for every placed item whose type or instance has the configured tag.
/// The note has no geometry and does not affect admissibility or metrics.
/// </summary>
public sealed class PadNoteRule : INoteRule
{
    public const string RuleId = "pad-note";
    public const string DefaultTag = "needs-pad";

    private readonly string _tag;

    public string Id => RuleId;
    public string RequiredTag => _tag;

    public PadNoteRule(string requiredTag = DefaultTag)
    {
        if (string.IsNullOrWhiteSpace(requiredTag))
        {
            throw new ArgumentException("Required tag must not be empty.", nameof(requiredTag));
        }

        _tag = requiredTag;
    }

    public IEnumerable<InformationalNote> Generate(FinalLayout layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);

        var placements = layout.AllPlacements.ToDictionary(p => p.ItemId);
        foreach (var item in context.Problem.Items)
        {
            var type = context.Catalog.GetType(item.TypeId);
            if (!type.HasTag(_tag) && !item.ExtraTags.Contains(_tag))
            {
                continue;
            }

            if (!placements.TryGetValue(item.Id, out var placement))
            {
                continue;
            }

            yield return new InformationalNote(
                NoteKind.Pad,
                $"Положить прокладку перед упаковкой товара {item.Id}.",
                item.Id,
                placement.PalletId,
                Id);
        }
    }
}
