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

/// <summary>
/// Rejects placing an item on top of any item that has the configured tag on its type or instance.
/// The proposed base must not overlap in X/Y with the top face of a tagged box at the same z;
/// side contact and edge-only touching remain allowed.
/// </summary>
public sealed class NoStackOnTaggedRule : IPlacementRule
{
    public const string RuleId = "no-stack-on-tagged";
    public const string FailureCode = "StackOnTaggedItem";
    public const string DefaultTag = "fragile";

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

            var box = placed.Box;
            if (box.Max.Z != baseBox.Min.Z)
            {
                continue;
            }

            if (!HasTag(placed.ItemId, context))
            {
                continue;
            }

            var overlapX = Math.Min(baseBox.Max.X, box.Max.X) - Math.Max(baseBox.Min.X, box.Min.X);
            var overlapY = Math.Min(baseBox.Max.Y, box.Max.Y) - Math.Max(baseBox.Min.Y, box.Min.Y);
            if (overlapX > 0 && overlapY > 0)
            {
                return RuleResult.Fail(
                    FailureCode,
                    $"Item '{proposal.ItemId}' cannot be placed on top of tagged item '{placed.ItemId}' (tag '{_tag}').");
            }
        }

        return RuleResult.Ok;
    }

    private bool HasTag(ItemId itemId, IRuleContext context)
    {
        var item = context.Catalog.GetItem(itemId);
        var type = context.Catalog.GetType(item.TypeId);
        return type.HasTag(_tag) || item.ExtraTags.Contains(_tag);
    }
}

/// <summary>
/// Rejects stacking an item on top of an incompatible item. Incompatibility is declared by tags:
/// <c>incompatible:&lt;tag&gt;</c> on one item conflicts with the plain tag <c>&lt;tag&gt;</c> on the
/// other item (in either direction). Only direct top/bottom contact with positive X/Y overlap is
/// checked; side contact and edge-only touching remain allowed.
/// </summary>
public sealed class TagCompatibilityRule : IPlacementRule
{
    public const string RuleId = "tag-compatibility";
    public const string FailureCode = "IncompatibleTags";
    public const string DefaultIncompatiblePrefix = "incompatible:";

    private readonly string _prefix;

    public string Id => RuleId;
    public string IncompatiblePrefix => _prefix;

    public TagCompatibilityRule(string incompatiblePrefix = DefaultIncompatiblePrefix)
    {
        if (string.IsNullOrWhiteSpace(incompatiblePrefix))
        {
            throw new ArgumentException("Incompatible tag prefix must not be empty.", nameof(incompatiblePrefix));
        }

        _prefix = incompatiblePrefix;
    }

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(context);

        var size = context.Catalog.GetSize(proposal.ItemId);
        var baseBox = OrientationGeometry.Place(size, proposal.Orientation, proposal.Origin);
        var proposalTags = GetTags(proposal.ItemId, context);

        foreach (var placed in layout.GetPlacedBoxes(proposal.PalletId))
        {
            if (placed.ItemId == proposal.ItemId)
            {
                continue;
            }

            var box = placed.Box;
            if (box.Max.Z != baseBox.Min.Z)
            {
                continue;
            }

            var overlapX = Math.Min(baseBox.Max.X, box.Max.X) - Math.Max(baseBox.Min.X, box.Min.X);
            var overlapY = Math.Min(baseBox.Max.Y, box.Max.Y) - Math.Max(baseBox.Min.Y, box.Min.Y);
            if (overlapX <= 0 || overlapY <= 0)
            {
                continue;
            }

            var conflict = FindConflict(proposalTags, GetTags(placed.ItemId, context));
            if (conflict is not null)
            {
                return RuleResult.Fail(
                    FailureCode,
                    $"Item '{proposal.ItemId}' cannot be stacked with incompatible item '{placed.ItemId}' ({conflict}).");
            }
        }

        return RuleResult.Ok;
    }

    private HashSet<string> GetTags(ItemId itemId, IRuleContext context)
    {
        var item = context.Catalog.GetItem(itemId);
        var type = context.Catalog.GetType(item.TypeId);
        var tags = new HashSet<string>(type.Tags, StringComparer.Ordinal);
        foreach (var tag in item.ExtraTags)
        {
            tags.Add(tag);
        }

        return tags;
    }

    private string? FindConflict(HashSet<string> first, HashSet<string> second)
    {
        foreach (var tag in first)
        {
            if (tag.StartsWith(_prefix, StringComparison.Ordinal))
            {
                var target = tag[_prefix.Length..];
                if (target.Length > 0 && second.Contains(target))
                {
                    return $"{tag} conflicts with {target}";
                }
            }
        }

        foreach (var tag in second)
        {
            if (tag.StartsWith(_prefix, StringComparison.Ordinal))
            {
                var target = tag[_prefix.Length..];
                if (target.Length > 0 && first.Contains(target))
                {
                    return $"{tag} conflicts with {target}";
                }
            }
        }

        return null;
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
