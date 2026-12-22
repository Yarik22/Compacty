using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Tests.Rules;

public sealed class TagCompatibilityRuleTests
{
    [Fact]
    public void Rule_RejectsStackingBetweenGeneralAndIncompatibleTaggedItems()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water" }),
            TestHelpers.Type("food", 60, 40, 20, Orientation.WDH, tags: new[] { "incompatible:water" }),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("food-1", "food"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var rule = new TagCompatibilityRule();

        var waterBelow = new LayoutView(
            new[] { TestHelpers.Place("water-1", "p1", 0, 0, 0) },
            problem.Catalog);
        var foodAbove = rule.Evaluate(
            new PlacementProposal(new ItemId("food-1"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            waterBelow,
            new RuleContext(problem));

        var foodBelow = new LayoutView(
            new[] { TestHelpers.Place("food-1", "p1", 0, 0, 0) },
            problem.Catalog);
        var waterAbove = rule.Evaluate(
            new PlacementProposal(new ItemId("water-1"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            foodBelow,
            new RuleContext(problem));

        var sideBySide = rule.Evaluate(
            new PlacementProposal(new ItemId("food-1"), new PalletId("p1"), Orientation.WDH, new Vec3(60, 0, 0)),
            waterBelow,
            new RuleContext(problem));

        Assert.False(foodAbove.IsSatisfied);
        Assert.Equal(TagCompatibilityRule.FailureCode, foodAbove.Code);
        Assert.False(waterAbove.IsSatisfied);
        Assert.True(sideBySide.IsSatisfied);
    }

    [Fact]
    public void Rule_AllowsStackingSameTagAndUnrelatedItems()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water" }),
            TestHelpers.Type("plain", 60, 40, 20, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("water-2", "water"),
            TestHelpers.Item("plain-1", "plain"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var rule = new TagCompatibilityRule();
        var layout = new LayoutView(
            new[] { TestHelpers.Place("water-1", "p1", 0, 0, 0) },
            problem.Catalog);

        var sameTag = rule.Evaluate(
            new PlacementProposal(new ItemId("water-2"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));
        var unrelated = rule.Evaluate(
            new PlacementProposal(new ItemId("plain-1"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));

        Assert.True(sameTag.IsSatisfied);
        Assert.True(unrelated.IsSatisfied);
    }

    [Fact]
    public void Rule_UsesInstanceExtraTagsAndCustomPrefix()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("plain", 60, 40, 20, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("a", "plain", tags: new[] { "water" }),
            TestHelpers.Item("b", "plain", tags: new[] { "incompatible:water" }),
            TestHelpers.Item("c", "plain", tags: new[] { "blocked:water" }),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("a", "p1", 0, 0, 0) },
            problem.Catalog);

        var incompatibleExtra = new TagCompatibilityRule().Evaluate(
            new PlacementProposal(new ItemId("b"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));
        var defaultPrefixIgnoresBlocked = new TagCompatibilityRule().Evaluate(
            new PlacementProposal(new ItemId("c"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));
        var customPrefixRejectsBlocked = new TagCompatibilityRule("blocked:").Evaluate(
            new PlacementProposal(new ItemId("c"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));

        Assert.False(incompatibleExtra.IsSatisfied);
        Assert.True(defaultPrefixIgnoresBlocked.IsSatisfied);
        Assert.False(customPrefixRejectsBlocked.IsSatisfied);
        Assert.Throws<ArgumentException>(() => new TagCompatibilityRule(" "));
    }

    [Fact]
    public void Rule_IgnoresOwnBoxAndAllowsEdgeTouch()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water", "incompatible:water" }),
        };
        var items = new[] { TestHelpers.Item("w", "water") };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("w", "p1", 0, 0, 0) },
            problem.Catalog);
        var rule = new TagCompatibilityRule();

        var self = rule.Evaluate(
            new PlacementProposal(new ItemId("w"), new PalletId("p1"), Orientation.WDH, Vec3.Zero),
            layout,
            new RuleContext(problem));

        var edge = rule.Evaluate(
            new PlacementProposal(new ItemId("w"), new PalletId("p1"), Orientation.WDH, new Vec3(60, 0, 20)),
            layout,
            new RuleContext(problem));

        Assert.True(self.IsSatisfied);
        Assert.True(edge.IsSatisfied);
    }

    [Fact]
    public void Validator_ReportsViolationForIncompatibleStacking()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water" }),
            TestHelpers.Type("food", 30, 30, 10, Orientation.WDH, tags: new[] { "incompatible:water" }),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("food-1", "food"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(
                    pallet,
                    new[]
                    {
                        TestHelpers.Place("water-1", "p1", 0, 0, 0),
                        TestHelpers.Place("food-1", "p1", 10, 10, 20),
                    }),
            },
            Array.Empty<ItemId>());

        var validation = new LayoutValidator().Validate(layout, problem, RuleSet.Default);

        Assert.False(validation.IsValid);
        Assert.Contains(
            validation.Violations,
            v => v.Code == $"Rule:{TagCompatibilityRule.RuleId}:{TagCompatibilityRule.FailureCode}" &&
                 v.ItemId == new ItemId("food-1"));
    }

    [Fact]
    public void Engine_DefaultRuleSetBlocksStackingBetweenIncompatibleTags()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 100, 100, 20, Orientation.WDH, tags: new[] { "water" }),
            TestHelpers.Type("food", 50, 50, 20, Orientation.WDH, tags: new[] { "incompatible:water" }),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("food-1", "food"),
        };
        var request = TestHelpers.Request(types, items, pallets: new[] { pallet });

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal("food-1", unplaced.ItemId.Value);
        Assert.True(unplaced.RejectionCounts["rule"] > 0);
        TestHelpers.AssertValid(result, request);

        var permissive = new RuleSet(new IPlacementRule[] { new OrientationRule(), new SupportRule() });
        var allowed = new PalletizationEngine().Solve(
            TestHelpers.Request(types, items, pallets: new[] { pallet }, rules: permissive));

        Assert.Equal(PalletizationStatus.Solved, allowed.Status);
        var food = Assert.Single(allowed.FinalLayout!.AllPlacements, p => p.ItemId == new ItemId("food-1"));
        Assert.Equal(20, food.Origin.Z);
    }
}
