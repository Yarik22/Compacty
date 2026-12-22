namespace Compacty.Palletization.Tests;

public class ValidationTests
{
    private static PalletizationProblem MakeProblem(
        PalletSpec[] pallets,
        PalletizationSettings? settings,
        params (string ItemId, int Width, int Depth, int Height, OrientationSet? Allowed)[] items)
    {
        var types = new List<ItemType>();
        var instances = new List<Item>();
        foreach (var (itemId, width, depth, height, allowed) in items)
        {
            var typeId = "type-" + itemId;
            types.Add(TestHelpers.Type(typeId, width, depth, height, allowed));
            instances.Add(TestHelpers.Item(itemId, typeId));
        }

        return TestHelpers.Problem(pallets, types, instances, settings);
    }

    private static FinalLayout SinglePalletLayout(PalletSpec pallet, params Placement[] placements) =>
        new(new[] { new PalletLayout(pallet, placements) }, Array.Empty<ItemId>());

    private static ValidationResult Validate(FinalLayout layout, PalletizationProblem problem, RuleSet? rules = null) =>
        new LayoutValidator().Validate(layout, problem, rules ?? RuleSet.Default);

    [Fact]
    public void ValidLayout_HasNoViolations()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, null, ("a", 500, 500, 500, null), ("b", 500, 500, 500, null));
        var layout = SinglePalletLayout(
            pallet,
            TestHelpers.Place("a", "p", 0, 0, 0),
            TestHelpers.Place("b", "p", 0, 0, 500));

        var result = Validate(layout, problem);
        Assert.True(result.IsValid);
        Assert.Empty(result.Violations);
    }

    [Fact]
    public void HorizontalBounds_RespectOverhangTolerance()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);

        var problem50 = MakeProblem(new[] { pallet }, TestHelpers.DefaultSettings(overhangToleranceMm: 50, minSupportRatio: Ratio.Zero), ("a", 1100, 1000, 100, null));
        var layoutX = SinglePalletLayout(pallet, TestHelpers.Place("a", "p", -50, 0, 0));
        Assert.True(Validate(layoutX, problem50).IsValid);

        var problem49 = MakeProblem(new[] { pallet }, TestHelpers.DefaultSettings(overhangToleranceMm: 49, minSupportRatio: Ratio.Zero), ("a", 1100, 1000, 100, null));
        var xResult = Validate(layoutX, problem49);
        Assert.False(xResult.IsValid);
        Assert.Contains(xResult.Violations, v => v.Code == ViolationCodes.HorizontalBoundsExceeded && v.ItemId == new ItemId("a"));

        var problemY50 = MakeProblem(new[] { pallet }, TestHelpers.DefaultSettings(overhangToleranceMm: 50, minSupportRatio: Ratio.Zero), ("a", 100, 1100, 100, null));
        var layoutY = SinglePalletLayout(pallet, TestHelpers.Place("a", "p", 0, -50, 0));
        Assert.True(Validate(layoutY, problemY50).IsValid);

        var problemY49 = MakeProblem(new[] { pallet }, TestHelpers.DefaultSettings(overhangToleranceMm: 49, minSupportRatio: Ratio.Zero), ("a", 100, 1100, 100, null));
        Assert.Contains(Validate(layoutY, problemY49).Violations, v => v.Code == ViolationCodes.HorizontalBoundsExceeded);
    }

    [Fact]
    public void Height_RespectsHeightTolerance()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var layout = SinglePalletLayout(pallet, TestHelpers.Place("a", "p", 0, 0, 0));

        var problem100 = MakeProblem(new[] { pallet }, TestHelpers.DefaultSettings(heightToleranceMm: 100, minSupportRatio: Ratio.Zero), ("a", 100, 100, 1100, null));
        Assert.True(Validate(layout, problem100).IsValid);

        var problem99 = MakeProblem(new[] { pallet }, TestHelpers.DefaultSettings(heightToleranceMm: 99, minSupportRatio: Ratio.Zero), ("a", 100, 100, 1100, null));
        var result = Validate(layout, problem99);
        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Code == ViolationCodes.HeightExceeded);
    }

    [Fact]
    public void BelowPalletBase_IsViolation()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var layout = SinglePalletLayout(pallet, TestHelpers.Place("a", "p", 0, 0, -1));
        var settings = TestHelpers.DefaultSettings(heightToleranceMm: 200, minSupportRatio: Ratio.Zero);
        var problem = MakeProblem(new[] { pallet }, settings, ("a", 100, 100, 100, null));

        var result = Validate(layout, problem);
        Assert.Contains(result.Violations, v => v.Code == ViolationCodes.BelowPalletBase);
    }

    [Fact]
    public void Overlap_And_InvalidOrientation_AreReported()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var settings = TestHelpers.DefaultSettings(minSupportRatio: Ratio.Zero);
        var problem = MakeProblem(new[] { pallet }, settings, ("a", 100, 100, 100, null), ("b", 100, 100, 100, null));

        var overlap = Validate(
            SinglePalletLayout(
                pallet,
                TestHelpers.Place("a", "p", 0, 0, 0),
                TestHelpers.Place("b", "p", 50, 0, 0)),
            problem);
        Assert.Single(overlap.Violations, v => v.Code == ViolationCodes.Overlap);

        var invalidOrientation = Validate(
            SinglePalletLayout(pallet, TestHelpers.Place("a", "p", 0, 0, 0, (Orientation)42)),
            problem);
        Assert.Contains(invalidOrientation.Violations, v => v.Code == ViolationCodes.InvalidOrientation);
        Assert.DoesNotContain(invalidOrientation.Violations, v => v.Code == ViolationCodes.Overlap);
    }

    [Fact]
    public void OrientationRule_RejectsDisallowedOrientation()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, null, ("a", 100, 200, 100, OrientationSet.From(Orientation.WDH)));
        var layout = SinglePalletLayout(pallet, TestHelpers.Place("a", "p", 0, 0, 0, Orientation.DWH));

        var result = Validate(layout, problem);
        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Code == "Rule:orientation:OrientationNotAllowed");
    }

    [Fact]
    public void SupportRule_ExactThresholdPasses_SlightlyBelowFails()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var settings = TestHelpers.DefaultSettings(
            overhangToleranceMm: 300,
            minSupportRatio: Ratio.Create(3, 4));

        var validProblem = MakeProblem(new[] { pallet }, settings, ("a", 1000, 1000, 100, null), ("b", 1000, 1000, 100, null));
        var valid = Validate(
            SinglePalletLayout(
                pallet,
                TestHelpers.Place("a", "p", 0, 0, 0),
                TestHelpers.Place("b", "p", 250, 0, 100)),
            validProblem);
        Assert.True(valid.IsValid);

        var invalid = Validate(
            SinglePalletLayout(
                pallet,
                TestHelpers.Place("a", "p", 0, 0, 0),
                TestHelpers.Place("b", "p", 251, 0, 100)),
            validProblem);
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Violations, v => v.Code == "Rule:support:SupportBelowThreshold" && v.ItemId == new ItemId("b"));
    }

    [Fact]
    public void SupportRule_ToleranceLowersThreshold()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var settings = TestHelpers.DefaultSettings(
            overhangToleranceMm: 300,
            minSupportRatio: Ratio.Create(3, 4),
            supportTolerance: Ratio.Create(1, 100));

        var problem = MakeProblem(new[] { pallet }, settings, ("a", 1000, 1000, 100, null), ("b", 1000, 1000, 100, null));

        // Effective threshold = 3/4 - 1/100 = 0.74. At x = 260 support = 0.74, at x = 261 support = 0.739.
        var passing = Validate(
            SinglePalletLayout(
                pallet,
                TestHelpers.Place("a", "p", 0, 0, 0),
                TestHelpers.Place("b", "p", 260, 0, 100)),
            problem);
        Assert.True(passing.IsValid);

        var failing = Validate(
            SinglePalletLayout(
                pallet,
                TestHelpers.Place("a", "p", 0, 0, 0),
                TestHelpers.Place("b", "p", 261, 0, 100)),
            problem);
        Assert.Contains(failing.Violations, v => v.Code == "Rule:support:SupportBelowThreshold");
    }

    [Fact]
    public void SupportRule_OverhangOutsidePalletIsNotSupported()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var settings80 = TestHelpers.DefaultSettings(overhangToleranceMm: 300, minSupportRatio: Ratio.Create(4, 5));
        var layout = SinglePalletLayout(
            pallet,
            TestHelpers.Place("a", "p", 0, 0, 0),
            TestHelpers.Place("b", "p", -100, 0, 100));

        var problem80 = MakeProblem(new[] { pallet }, settings80, ("a", 800, 1000, 100, null), ("b", 1000, 1000, 100, null));
        Assert.True(Validate(layout, problem80).IsValid);

        var settings90 = TestHelpers.DefaultSettings(overhangToleranceMm: 300, minSupportRatio: Ratio.Create(9, 10));
        var problem90 = MakeProblem(new[] { pallet }, settings90, ("a", 800, 1000, 100, null), ("b", 1000, 1000, 100, null));
        var result = Validate(layout, problem90);
        Assert.Contains(result.Violations, v => v.Code == "Rule:support:SupportBelowThreshold" && v.ItemId == new ItemId("b"));
    }

    [Fact]
    public void PalletSet_UnknownMissingAndMismatch_AreReported()
    {
        var p1 = TestHelpers.Pallet("p1", 1000, 1000, 1000);
        var p2 = TestHelpers.Pallet("p2", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { p1, p2 }, null, ("a", 100, 100, 100, null));

        var onlyP1 = new FinalLayout(
            new[] { new PalletLayout(p1, new[] { TestHelpers.Place("a", "p1", 0, 0, 0) }) },
            Array.Empty<ItemId>());
        var missing = Validate(onlyP1, problem);
        Assert.Contains(missing.Violations, v => v.Code == ViolationCodes.MissingPallet && v.PalletId == new PalletId("p2"));

        var unknownPallet = TestHelpers.Pallet("px", 1000, 1000, 1000);
        var unknownLayout = new FinalLayout(
            new[] { new PalletLayout(p1, new[] { TestHelpers.Place("a", "p1", 0, 0, 0) }), new PalletLayout(unknownPallet, Array.Empty<Placement>()) },
            Array.Empty<ItemId>());
        var unknown = Validate(unknownLayout, problem);
        Assert.Contains(unknown.Violations, v => v.Code == ViolationCodes.UnknownPallet && v.PalletId == new PalletId("px"));

        var mismatchPallet = TestHelpers.Pallet("p1", 999, 1000, 1000);
        var mismatchLayout = new FinalLayout(
            new[] { new PalletLayout(mismatchPallet, new[] { TestHelpers.Place("a", "p1", 0, 0, 0) }), new PalletLayout(p2, Array.Empty<Placement>()) },
            Array.Empty<ItemId>());
        var mismatch = Validate(mismatchLayout, problem);
        Assert.Contains(mismatch.Violations, v => v.Code == ViolationCodes.PalletMismatch && v.PalletId == new PalletId("p1"));
    }

    [Fact]
    public void ItemAccounting_MissingAndUnknownItems_AreReported()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, null, ("a", 100, 100, 100, null));

        var missing = Validate(
            new FinalLayout(new[] { new PalletLayout(pallet, Array.Empty<Placement>()) }, Array.Empty<ItemId>()),
            problem);
        Assert.Contains(missing.Violations, v => v.Code == ViolationCodes.MissingItem && v.ItemId == new ItemId("a"));

        var unknownUnplaced = Validate(
            new FinalLayout(
                new[] { new PalletLayout(pallet, Array.Empty<Placement>()) },
                new[] { new ItemId("a"), new ItemId("ghost") }),
            problem);
        Assert.Single(unknownUnplaced.Violations, v => v.Code == ViolationCodes.UnknownItem && v.ItemId == new ItemId("ghost"));

        var unknownPlaced = Validate(
            new FinalLayout(
                new[] { new PalletLayout(pallet, new[] { TestHelpers.Place("ghost", "p", 0, 0, 0) }) },
                new[] { new ItemId("a") }),
            problem);
        Assert.Single(unknownPlaced.Violations, v => v.Code == ViolationCodes.UnknownItem && v.ItemId == new ItemId("ghost"));
    }

    [Fact]
    public void CustomRules_AreEvaluated_WithPrefixedCodes()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, null, ("a", 100, 100, 100, null));
        var layout = SinglePalletLayout(pallet, TestHelpers.Place("a", "p", 0, 0, 0));

        var placementRules = new RuleSet(
            new IPlacementRule[] { new OrientationRule(), new SupportRule(), new RejectItemRule("a") });
        var placementResult = Validate(layout, problem, placementRules);
        Assert.Contains(placementResult.Violations, v => v.Code == "Rule:custom-place:MyCode" && v.ItemId == new ItemId("a"));

        var finalRules = new RuleSet(
            new IPlacementRule[] { new OrientationRule(), new SupportRule() },
            new IFinalLayoutRule[] { new FailingFinalRule() });
        var finalResult = Validate(layout, problem, finalRules);
        Assert.Contains(finalResult.Violations, v => v.Code == "FinalRule:custom-final:NotEmpty");
    }

    [Fact]
    public void MultipleViolations_AreAllListed()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var settings = TestHelpers.DefaultSettings(minSupportRatio: Ratio.Zero);
        var problem = MakeProblem(new[] { pallet }, settings, ("a", 300, 300, 1100, null), ("b", 300, 300, 1100, null));
        var layout = SinglePalletLayout(
            pallet,
            TestHelpers.Place("a", "p", 900, 0, 0),
            TestHelpers.Place("b", "p", 950, 0, 0));

        var result = Validate(layout, problem);
        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Code == ViolationCodes.HorizontalBoundsExceeded);
        Assert.Contains(result.Violations, v => v.Code == ViolationCodes.HeightExceeded);
        Assert.Contains(result.Violations, v => v.Code == ViolationCodes.Overlap);
    }

    private sealed class RejectItemRule : IPlacementRule
    {
        private readonly ItemId _itemId;

        public string Id => "custom-place";

        public RejectItemRule(string itemId) => _itemId = new ItemId(itemId);

        public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context) =>
            proposal.ItemId == _itemId
                ? RuleResult.Fail("MyCode", "Item rejected by custom rule.")
                : RuleResult.Ok;
    }

    private sealed class FailingFinalRule : IFinalLayoutRule
    {
        public string Id => "custom-final";

        public RuleResult Evaluate(FinalLayout layout, IRuleContext context) =>
            RuleResult.Fail("NotEmpty", "Final layout rejected.");
    }
}
