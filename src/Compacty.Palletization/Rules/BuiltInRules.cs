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
