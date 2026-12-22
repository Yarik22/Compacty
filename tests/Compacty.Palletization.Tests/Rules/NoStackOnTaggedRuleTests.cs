using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Tests.Rules;

public sealed class NoStackOnTaggedRuleTests
{
    [Fact]
    public void Rule_RejectsAnyOverlapAboveTaggedItem()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("glass", 60, 40, 20, Orientation.WDH, tags: new[] { "fragile" }),
            TestHelpers.Type("box", 30, 30, 10, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("glass-1", "glass"),
            TestHelpers.Item("box-1", "box"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("glass-1", "p1", 0, 0, 0) },
            problem.Catalog);
        var rule = new NoStackOnTaggedRule();

        var full = rule.Evaluate(
            new PlacementProposal(new ItemId("box-1"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20)),
            layout,
            new RuleContext(problem));
        var partial = rule.Evaluate(
            new PlacementProposal(new ItemId("box-1"), new PalletId("p1"), Orientation.WDH, new Vec3(50, 0, 20)),
            layout,
            new RuleContext(problem));

        Assert.False(full.IsSatisfied);
        Assert.Equal(NoStackOnTaggedRule.FailureCode, full.Code);
        Assert.False(partial.IsSatisfied);
    }

    [Fact]
    public void Rule_AllowsSideContactAndEdgeTouchAtTopHeight()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("glass", 60, 40, 20, Orientation.WDH, tags: new[] { "fragile" }),
            TestHelpers.Type("box", 30, 30, 10, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("glass-1", "glass"),
            TestHelpers.Item("box-1", "box"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("glass-1", "p1", 0, 0, 0) },
            problem.Catalog);
        var rule = new NoStackOnTaggedRule();

        var side = rule.Evaluate(
            new PlacementProposal(new ItemId("box-1"), new PalletId("p1"), Orientation.WDH, new Vec3(60, 0, 0)),
            layout,
            new RuleContext(problem));
        var edge = rule.Evaluate(
            new PlacementProposal(new ItemId("box-1"), new PalletId("p1"), Orientation.WDH, new Vec3(60, 0, 20)),
            layout,
            new RuleContext(problem));

        Assert.True(side.IsSatisfied);
        Assert.True(edge.IsSatisfied);
    }

    [Fact]
    public void Rule_UsesInstanceExtraTagsAndCustomTag()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);

        var extraProblem = TestHelpers.Problem(
            new[] { pallet },
            new[] { TestHelpers.Type("plain", 60, 40, 20, Orientation.WDH) },
            new[]
            {
                TestHelpers.Item("a", "plain", tags: new[] { "fragile" }),
                TestHelpers.Item("b", "plain"),
            });
        var extraLayout = new LayoutView(
            new[] { TestHelpers.Place("a", "p1", 0, 0, 0) },
            extraProblem.Catalog);
        var proposalB = new PlacementProposal(new ItemId("b"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20));
        Assert.False(new NoStackOnTaggedRule().Evaluate(proposalB, extraLayout, new RuleContext(extraProblem)).IsSatisfied);
        Assert.True(new NoStackOnTaggedRule("no-stack").Evaluate(proposalB, extraLayout, new RuleContext(extraProblem)).IsSatisfied);

        var typeProblem = TestHelpers.Problem(
            new[] { pallet },
            new[] { TestHelpers.Type("plain", 60, 40, 20, Orientation.WDH, tags: new[] { "no-stack" }) },
            new[]
            {
                TestHelpers.Item("c", "plain"),
                TestHelpers.Item("d", "plain"),
            });
        var typeLayout = new LayoutView(
            new[] { TestHelpers.Place("c", "p1", 0, 0, 0) },
            typeProblem.Catalog);
        var proposalD = new PlacementProposal(new ItemId("d"), new PalletId("p1"), Orientation.WDH, new Vec3(0, 0, 20));
        Assert.True(new NoStackOnTaggedRule().Evaluate(proposalD, typeLayout, new RuleContext(typeProblem)).IsSatisfied);
        Assert.False(new NoStackOnTaggedRule("no-stack").Evaluate(proposalD, typeLayout, new RuleContext(typeProblem)).IsSatisfied);
    }

    [Fact]
    public void Rule_RejectsBlankCustomTag()
    {
        Assert.Throws<ArgumentException>(() => new NoStackOnTaggedRule(" "));
    }

    [Fact]
    public void Rule_IgnoresProposalItselfDuringFinalValidation()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("glass", 60, 40, 20, Orientation.WDH, tags: new[] { "fragile" }),
        };
        var items = new[] { TestHelpers.Item("glass-1", "glass") };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new LayoutView(
            new[] { TestHelpers.Place("glass-1", "p1", 0, 0, 0) },
            problem.Catalog);
        var proposal = new PlacementProposal(new ItemId("glass-1"), new PalletId("p1"), Orientation.WDH, Vec3.Zero);

        var result = new NoStackOnTaggedRule().Evaluate(proposal, layout, new RuleContext(problem));

        Assert.True(result.IsSatisfied);
    }

    [Fact]
    public void Validator_ReportsViolationForStackingOnFragile()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("glass", 60, 40, 20, Orientation.WDH, tags: new[] { "fragile" }),
            TestHelpers.Type("box", 30, 30, 10, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("glass-1", "glass"),
            TestHelpers.Item("box-1", "box"),
        };
        var problem = TestHelpers.Problem(new[] { pallet }, types, items);
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(
                    pallet,
                    new[]
                    {
                        TestHelpers.Place("glass-1", "p1", 0, 0, 0),
                        TestHelpers.Place("box-1", "p1", 10, 10, 20),
                    }),
            },
            Array.Empty<ItemId>());

        var validation = new LayoutValidator().Validate(layout, problem, RuleSet.Default);

        Assert.False(validation.IsValid);
        Assert.Contains(
            validation.Violations,
            v => v.Code == $"Rule:{NoStackOnTaggedRule.RuleId}:{NoStackOnTaggedRule.FailureCode}" &&
                 v.ItemId == new ItemId("box-1"));
    }

    [Fact]
    public void Engine_DefaultRuleSetBlocksStackingOnFragileItem()
    {
        var pallet = TestHelpers.Pallet("p1", 100, 100, 100);
        var types = new[]
        {
            TestHelpers.Type("glass", 100, 100, 20, Orientation.WDH, tags: new[] { "fragile" }),
            TestHelpers.Type("box", 50, 50, 20, Orientation.WDH),
        };
        var items = new[]
        {
            TestHelpers.Item("glass-1", "glass"),
            TestHelpers.Item("box-1", "box"),
        };
        var request = TestHelpers.Request(types, items, pallets: new[] { pallet });

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal("box-1", unplaced.ItemId.Value);
        Assert.True(unplaced.RejectionCounts["rule"] > 0);
        TestHelpers.AssertValid(result, request);

        var permissive = new RuleSet(new IPlacementRule[] { new OrientationRule(), new SupportRule() });
        var allowed = new PalletizationEngine().Solve(
            TestHelpers.Request(types, items, pallets: new[] { pallet }, rules: permissive));

        Assert.Equal(PalletizationStatus.Solved, allowed.Status);
        var box = Assert.Single(allowed.FinalLayout!.AllPlacements, p => p.ItemId == new ItemId("box-1"));
        Assert.Equal(20, box.Origin.Z);
    }
}
