using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Tests.Rules;

public sealed class NoStackOnSameTagRuleTests
{
    [Fact]
    public void Rule_RejectsSameTagStackingButAllowsOtherItemsOnWater()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water" }),
            TestHelpers.Type("plain", 30, 30, 10, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("water-2", "water"),
            TestHelpers.Item("plain-1", "plain"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("water-1", "p1", 0, 0, 0) },
            problem.Catalog);
        var rule = new NoStackOnSameTagRule();

        var waterOnWater = rule.Evaluate(
            new PlacementProposal(new ItemId("water-2"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));
        var plainOnWater = rule.Evaluate(
            new PlacementProposal(new ItemId("plain-1"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));
        var side = rule.Evaluate(
            new PlacementProposal(new ItemId("water-2"), new PalletId("p1"), Orientation.WDH, new Vec3(60, 0, 0)),
            layout,
            new RuleContext(problem));

        Assert.False(waterOnWater.IsSatisfied);
        Assert.Equal(NoStackOnSameTagRule.FailureCode, waterOnWater.Code);
        Assert.True(plainOnWater.IsSatisfied);
        Assert.True(side.IsSatisfied);
    }

    [Fact]
    public void Rule_UsesInstanceExtraTagsAndCustomTag()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("plain", 60, 40, 20, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("a", "plain", tags: new[] { "water" }),
            TestHelpers.Item("b", "plain", tags: new[] { "water" }),
            TestHelpers.Item("c", "plain", tags: new[] { "liquid" }),
            TestHelpers.Item("d", "plain", tags: new[] { "liquid" }),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("a", "p1", 0, 0, 0) },
            problem.Catalog);

        var extraTag = new NoStackOnSameTagRule().Evaluate(
            new PlacementProposal(new ItemId("b"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));

        var liquidLayout = new LayoutView(
            new[] { TestHelpers.Place("c", "p1", 0, 0, 0) },
            problem.Catalog);
        var defaultIgnoresLiquid = new NoStackOnSameTagRule().Evaluate(
            new PlacementProposal(new ItemId("d"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            liquidLayout,
            new RuleContext(problem));
        var customLiquid = new NoStackOnSameTagRule("liquid").Evaluate(
            new PlacementProposal(new ItemId("d"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            liquidLayout,
            new RuleContext(problem));

        Assert.False(extraTag.IsSatisfied);
        Assert.True(defaultIgnoresLiquid.IsSatisfied);
        Assert.False(customLiquid.IsSatisfied);
        Assert.Throws<ArgumentException>(() => new NoStackOnSameTagRule(" "));
    }

    [Fact]
    public void Rule_IgnoresOwnBoxAndAllowsEdgeTouch()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water" }),
        };
        var items = new[] { TestHelpers.Item("w", "water") };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("w", "p1", 0, 0, 0) },
            problem.Catalog);
        var rule = new NoStackOnSameTagRule();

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
    public void Validator_ReportsViolationForWaterOnWater()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 60, 40, 20, Orientation.WDH, tags: new[] { "water" }),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("water-2", "water"),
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
                        TestHelpers.Place("water-2", "p1", 0, 0, 20),
                    }),
            },
            Array.Empty<ItemId>());

        var validation = new LayoutValidator().Validate(layout, problem, RuleSet.Default);

        Assert.False(validation.IsValid);
        Assert.Contains(
            validation.Violations,
            v => v.Code == $"Rule:{NoStackOnSameTagRule.RuleId}:{NoStackOnSameTagRule.FailureCode}" &&
                 v.ItemId == new ItemId("water-2"));
    }

    [Fact]
    public void Engine_DefaultRuleSetBlocksWaterOnWater()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("water", 100, 100, 20, Orientation.WDH, tags: new[] { "water" }),
        };
        var items = new[]
        {
            TestHelpers.Item("water-1", "water"),
            TestHelpers.Item("water-2", "water"),
        };
        var request = TestHelpers.Request(types, items, pallets: new[] { pallet });

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal("water-2", unplaced.ItemId.Value);
        Assert.True(unplaced.RejectionCounts["rule"] > 0);
        TestHelpers.AssertValid(result, request);

        var permissive = new RuleSet(new IPlacementRule[] { new OrientationRule(), new SupportRule() });
        var allowed = new PalletizationEngine().Solve(
            TestHelpers.Request(types, items, pallets: new[] { pallet }, rules: permissive));

        Assert.Equal(PalletizationStatus.Solved, allowed.Status);
        var second = Assert.Single(allowed.FinalLayout!.AllPlacements, p => p.ItemId == new ItemId("water-2"));
        Assert.Equal(20, second.Origin.Z);
    }
}
