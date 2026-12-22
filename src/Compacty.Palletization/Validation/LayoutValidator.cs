using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Validation;

public static class ViolationCodes
{
    public const string DuplicatePlacement = "DuplicatePlacement";
    public const string UnknownPallet = "UnknownPallet";
    public const string PalletMismatch = "PalletMismatch";
    public const string MissingPallet = "MissingPallet";
    public const string UnknownItem = "UnknownItem";
    public const string MissingItem = "MissingItem";
    public const string DuplicateUnplaced = "DuplicateUnplaced";
    public const string ItemPlacedAndUnplaced = "ItemPlacedAndUnplaced";
    public const string InvalidOrientation = "InvalidOrientation";
    public const string BelowPalletBase = "BelowPalletBase";
    public const string HorizontalBoundsExceeded = "HorizontalBoundsExceeded";
    public const string HeightExceeded = "HeightExceeded";
    public const string Overlap = "Overlap";
    public const string RuleFailedPrefix = "Rule";
    public const string FinalRuleFailedPrefix = "FinalRule";
}

public sealed record Violation(
    string Code,
    string Message,
    ItemId? ItemId = null,
    PalletId? PalletId = null);

public sealed class ValidationResult
{
    public bool IsValid => Violations.Count == 0;
    public IReadOnlyList<Violation> Violations { get; }

    public ValidationResult(IEnumerable<Violation> violations)
    {
        ArgumentNullException.ThrowIfNull(violations);
        Violations = violations.ToList().AsReadOnly();
    }
}

/// <summary>
/// Independent final-layout validator. It re-computes geometry and support from scratch and never
/// reuses optimizer caches or incremental state.
/// </summary>
public sealed class LayoutValidator
{
    public ValidationResult Validate(FinalLayout layout, PalletizationProblem problem, RuleSet rules)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(rules);

        var violations = new List<Violation>();
        var context = new RuleContext(problem);
        var problemPallets = problem.Pallets.ToDictionary(p => p.Id);
        var layoutPalletIds = new HashSet<PalletId>();

        foreach (var palletLayout in layout.Pallets)
        {
            if (!layoutPalletIds.Add(palletLayout.Pallet.Id))
            {
                violations.Add(new Violation(
                    ViolationCodes.UnknownPallet,
                    $"Pallet '{palletLayout.Pallet.Id}' appears in the layout more than once.",
                    PalletId: palletLayout.Pallet.Id));
                continue;
            }

            if (!problemPallets.TryGetValue(palletLayout.Pallet.Id, out var expected))
            {
                violations.Add(new Violation(
                    ViolationCodes.UnknownPallet,
                    $"Pallet '{palletLayout.Pallet.Id}' is not defined in the problem.",
                    PalletId: palletLayout.Pallet.Id));
                continue;
            }

            if (palletLayout.Pallet.Width != expected.Width ||
                palletLayout.Pallet.Depth != expected.Depth ||
                palletLayout.Pallet.MaxHeight != expected.MaxHeight)
            {
                violations.Add(new Violation(
                    ViolationCodes.PalletMismatch,
                    $"Parameters of pallet '{palletLayout.Pallet.Id}' in the layout differ from the problem.",
                    PalletId: palletLayout.Pallet.Id));
            }
        }

        foreach (var pallet in problem.Pallets)
        {
            if (!layoutPalletIds.Contains(pallet.Id))
            {
                violations.Add(new Violation(
                    ViolationCodes.MissingPallet,
                    $"Pallet '{pallet.Id}' is missing from the layout.",
                    PalletId: pallet.Id));
            }
        }

        var placedIds = new HashSet<ItemId>();
        var validPlacements = new List<Placement>();

        foreach (var palletLayout in layout.Pallets)
        {
            if (!problemPallets.TryGetValue(palletLayout.Pallet.Id, out var expectedPallet))
            {
                expectedPallet = palletLayout.Pallet;
            }

            var boxesOnPallet = new List<(Placement Placement, Box3 Box)>();
            foreach (var placement in palletLayout.Placements)
            {
                if (!placedIds.Add(placement.ItemId))
                {
                    violations.Add(new Violation(
                        ViolationCodes.DuplicatePlacement,
                        $"Item '{placement.ItemId}' is placed more than once.",
                        placement.ItemId,
                        placement.PalletId));
                    continue;
                }

                if (!problem.Catalog.TryGetItem(placement.ItemId, out var item) || item is null)
                {
                    violations.Add(new Violation(
                        ViolationCodes.UnknownItem,
                        $"Placed item '{placement.ItemId}' is not defined in the problem.",
                        placement.ItemId,
                        placement.PalletId));
                    continue;
                }

                if (placement.PalletId != palletLayout.Pallet.Id || !problemPallets.ContainsKey(placement.PalletId))
                {
                    violations.Add(new Violation(
                        ViolationCodes.PalletMismatch,
                        $"Placement of item '{placement.ItemId}' references unknown pallet '{placement.PalletId}'.",
                        placement.ItemId,
                        placement.PalletId));
                    continue;
                }

                if (!Enum.IsDefined(placement.Orientation))
                {
                    violations.Add(new Violation(
                        ViolationCodes.InvalidOrientation,
                        $"Item '{placement.ItemId}' has invalid orientation value {(int)placement.Orientation}.",
                        placement.ItemId,
                        placement.PalletId));
                    continue;
                }

                var size = problem.Catalog.GetSize(placement.ItemId);
                var box = OrientationGeometry.Place(size, placement.Orientation, placement.Origin);

                if (box.Min.Z < 0)
                {
                    violations.Add(new Violation(
                        ViolationCodes.BelowPalletBase,
                        $"Item '{placement.ItemId}' starts below the pallet base: z = {box.Min.Z} mm.",
                        placement.ItemId,
                        placement.PalletId));
                }

                var overhang = BoxGeometry.HorizontalOverhang(box, expectedPallet);
                if (overhang.Exceeds(problem.Settings.Boundaries.OverhangToleranceMm))
                {
                    violations.Add(new Violation(
                        ViolationCodes.HorizontalBoundsExceeded,
                        $"Item '{placement.ItemId}' overhangs the pallet by {overhang.Max} mm " +
                        $"(-X {overhang.NegativeX}, +X {overhang.PositiveX}, -Y {overhang.NegativeY}, +Y {overhang.PositiveY}); " +
                        $"allowed {problem.Settings.Boundaries.OverhangToleranceMm} mm.",
                        placement.ItemId,
                        placement.PalletId));
                }

                var heightExcess = BoxGeometry.HeightExcess(box, expectedPallet);
                if (BoxGeometry.ExceedsHeight(box, expectedPallet, problem.Settings.Boundaries.HeightToleranceMm))
                {
                    violations.Add(new Violation(
                        ViolationCodes.HeightExceeded,
                        $"Item '{placement.ItemId}' exceeds pallet height by {heightExcess} mm; " +
                        $"allowed {problem.Settings.Boundaries.HeightToleranceMm} mm.",
                        placement.ItemId,
                        placement.PalletId));
                }

                validPlacements.Add(placement);
                boxesOnPallet.Add((placement, box));
            }

            for (var i = 0; i < boxesOnPallet.Count; i++)
            {
                for (var j = i + 1; j < boxesOnPallet.Count; j++)
                {
                    var first = boxesOnPallet[i];
                    var second = boxesOnPallet[j];
                    if (BoxGeometry.Overlaps(first.Box, second.Box))
                    {
                        violations.Add(new Violation(
                            ViolationCodes.Overlap,
                            $"Items '{first.Placement.ItemId}' and '{second.Placement.ItemId}' overlap on pallet '{expectedPallet.Id}'.",
                            first.Placement.ItemId,
                            expectedPallet.Id));
                    }
                }
            }
        }

        var unplacedIds = new HashSet<ItemId>();
        foreach (var itemId in layout.Unplaced)
        {
            if (!problem.Catalog.TryGetItem(itemId, out _))
            {
                violations.Add(new Violation(
                    ViolationCodes.UnknownItem,
                    $"Unplaced item '{itemId}' is not defined in the problem.",
                    itemId));
                continue;
            }

            if (!unplacedIds.Add(itemId))
            {
                violations.Add(new Violation(
                    ViolationCodes.DuplicateUnplaced,
                    $"Item '{itemId}' appears more than once in the unplaced list.",
                    itemId));
            }

            if (placedIds.Contains(itemId))
            {
                violations.Add(new Violation(
                    ViolationCodes.ItemPlacedAndUnplaced,
                    $"Item '{itemId}' is both placed and listed as unplaced.",
                    itemId));
            }
        }

        foreach (var item in problem.Items)
        {
            if (!placedIds.Contains(item.Id) && !unplacedIds.Contains(item.Id))
            {
                violations.Add(new Violation(
                    ViolationCodes.MissingItem,
                    $"Item '{item.Id}' is neither placed nor listed as unplaced.",
                    item.Id));
            }
        }

        var view = new LayoutView(validPlacements, problem.Catalog);
        foreach (var placement in validPlacements)
        {
            var proposal = PlacementProposal.FromPlacement(placement);
            foreach (var rule in rules.PlacementRules)
            {
                var result = rule.Evaluate(proposal, view, context);
                if (!result.IsSatisfied)
                {
                    violations.Add(new Violation(
                        $"{ViolationCodes.RuleFailedPrefix}:{rule.Id}:{result.Code ?? "Failed"}",
                        result.Message ?? $"Rule '{rule.Id}' rejected item '{placement.ItemId}'.",
                        placement.ItemId,
                        placement.PalletId));
                }
            }
        }

        foreach (var rule in rules.FinalLayoutRules)
        {
            var result = rule.Evaluate(layout, context);
            if (!result.IsSatisfied)
            {
                violations.Add(new Violation(
                    $"{ViolationCodes.FinalRuleFailedPrefix}:{rule.Id}:{result.Code ?? "Failed"}",
                    result.Message ?? $"Final layout rule '{rule.Id}' was not satisfied."));
            }
        }

        return new ValidationResult(violations);
    }
}
