using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Tests.Rules;

public sealed class UprightTaggedOrientationRuleTests
{
    [Fact]
    public void Rule_AllowsUprightOrientationsAndRejectsSideOrInverted()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("fragile", 100, 80, 60, tags: new[] { "fragile" }),
        };
        var items = new[] { TestHelpers.Item("f1", "fragile") };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(Array.Empty<Placement>(), problem.Catalog);
        var rule = new UprightTaggedOrientationRule();

        Assert.True(rule.Evaluate(
            new PlacementProposal(new ItemId("f1"), new PalletId("p1"), Orientation.WDH, Vec3.Zero),
            layout,
            new RuleContext(problem)).IsSatisfied);
        Assert.True(rule.Evaluate(
            new PlacementProposal(new ItemId("f1"), new PalletId("p1"), Orientation.DWH, Vec3.Zero),
            layout,
            new RuleContext(problem)).IsSatisfied);

        foreach (var orientation in new[] { Orientation.WHD, Orientation.HWD, Orientation.DHW, Orientation.HDW })
        {
            var result = rule.Evaluate(
                new PlacementProposal(new ItemId("f1"), new PalletId("p1"), orientation, Vec3.Zero),
                layout,
                new RuleContext(problem));
            Assert.False(result.IsSatisfied);
            Assert.Equal(UprightTaggedOrientationRule.FailureCode, result.Code);
        }
    }

    [Fact]
    public void Rule_AllowsUntaggedItemsAndUsesInstanceTagsAndCustomTag()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("plain", 100, 80, 60),
            TestHelpers.Type("glass", 100, 80, 60, tags: new[] { "glass" }),
        };
        var items = new[]
        {
            TestHelpers.Item("plain-1", "plain"),
            TestHelpers.Item("fragile-extra", "plain", tags: new[] { "fragile" }),
            TestHelpers.Item("glass-1", "glass"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(Array.Empty<Placement>(), problem.Catalog);
        var rule = new UprightTaggedOrientationRule();
        var proposal = new PlacementProposal(
            new ItemId("plain-1"),
            new PalletId("p1"),
            Orientation.WHD,
            Vec3.Zero);

        Assert.True(rule.Evaluate(proposal, layout, new RuleContext(problem)).IsSatisfied);
        Assert.False(rule.Evaluate(
            new PlacementProposal(new ItemId("fragile-extra"), new PalletId("p1"), Orientation.WHD, Vec3.Zero),
            layout,
            new RuleContext(problem)).IsSatisfied);
        Assert.True(rule.Evaluate(
            new PlacementProposal(new ItemId("glass-1"), new PalletId("p1"), Orientation.WHD, Vec3.Zero),
            layout,
            new RuleContext(problem)).IsSatisfied);
        Assert.False(new UprightTaggedOrientationRule("glass").Evaluate(
            new PlacementProposal(new ItemId("glass-1"), new PalletId("p1"), Orientation.WHD, Vec3.Zero),
            layout,
            new RuleContext(problem)).IsSatisfied);
        Assert.Throws<ArgumentException>(() => new UprightTaggedOrientationRule(" "));
    }

    [Fact]
    public void Validator_ReportsViolationForNonUprightFragile()
    {
        var pallet = TestHelpers.Pallet("p1", 1000, 1000, 1000);
        var types = new[]
        {
            TestHelpers.Type("fragile", 100, 200, 300, tags: new[] { "fragile" }),
        };
        var items = new[] { TestHelpers.Item("fragile-1", "fragile") };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(
                    pallet,
                    new[] { TestHelpers.Place("fragile-1", "p1", 0, 0, 0, Orientation.WHD) }),
            },
            Array.Empty<ItemId>());

        var validation = new LayoutValidator().Validate(layout, problem, RuleSet.Default);

        Assert.False(validation.IsValid);
        Assert.Contains(
            validation.Violations,
            v => v.Code == $"Rule:{UprightTaggedOrientationRule.RuleId}:{UprightTaggedOrientationRule.FailureCode}" &&
                 v.ItemId == new ItemId("fragile-1"));
    }

    [Fact]
    public void Engine_DefaultRuleSetRejectsFragileThatRequiresTilting()
    {
        var pallet = TestHelpers.Pallet("p1", 500, 400, 1000);
        var types = new[]
        {
            TestHelpers.Type(
                "fragile",
                600,
                400,
                300,
                OrientationSet.From(Orientation.DHW),
                tags: new[] { "fragile" }),
        };
        var items = new[] { TestHelpers.Item("fragile-1", "fragile") };
        var request = TestHelpers.Request(types, items, pallets: new[] { pallet });

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(0, result.Evaluation!.PlacedCount);
        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal("fragile-1", unplaced.ItemId.Value);
        Assert.True(unplaced.RejectionCounts["rule"] > 0);
        TestHelpers.AssertValid(result, request);

        var permissive = new RuleSet(
            new IPlacementRule[] { new OrientationRule(), new SupportRule(), new NoStackOnTaggedRule(), new NoStackOnSameTagRule() });
        var allowed = new PalletizationEngine().Solve(
            TestHelpers.Request(types, items, pallets: new[] { pallet }, rules: permissive));

        Assert.Equal(PalletizationStatus.Solved, allowed.Status);
        var placement = Assert.Single(allowed.FinalLayout!.AllPlacements);
        Assert.Equal(Orientation.DHW, placement.Orientation);
    }
}
