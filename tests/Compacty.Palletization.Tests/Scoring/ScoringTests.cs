namespace Compacty.Palletization.Tests;

public class ScoringTests
{
    private static Ratio? P(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var parts = value.Split('/');
        return parts.Length == 1 ? Ratio.Create(long.Parse(parts[0]), 1) : Ratio.Create(long.Parse(parts[0]), long.Parse(parts[1]));
    }

    private static SolutionEvaluation MakeEval(
        bool valid = true,
        int placed = 4,
        bool gates = true,
        string? perimeter = "0",
        string? top = "0",
        string? imbalance = "0",
        string? free = "0",
        string tie = "a")
    {
        var worstFree = P(free);
        var aggregate = new AggregateMetrics(1, P(perimeter), P(top), worstFree, worstFree, worstFree, P(imbalance), null, null);
        var measurements = new LayoutMeasurements(Array.Empty<PalletMetrics>(), aggregate);
        return new SolutionEvaluation(
            valid,
            gates,
            Array.Empty<Violation>(),
            Array.Empty<GateViolation>(),
            measurements,
            placed,
            placed,
            EvaluationPolicy.DeriveStatus(placed, placed, gates),
            tie);
    }

    private static void AssertBetter(SolutionEvaluation better, SolutionEvaluation worse)
    {
        Assert.True(SolutionComparer.Instance.Compare(better, worse) < 0, "Expected the first evaluation to be better.");
        Assert.True(SolutionComparer.Instance.Compare(worse, better) > 0, "Comparison must be antisymmetric.");
    }

    [Theory]
    [InlineData(4, 4, true, PalletizationStatus.Solved)]
    [InlineData(3, 4, true, PalletizationStatus.PartiallyPlaced)]
    [InlineData(4, 4, false, PalletizationStatus.SolvedBelowTolerance)]
    [InlineData(3, 4, false, PalletizationStatus.PartiallyPlacedBelowTolerance)]
    public void DeriveStatus_CoversAllFourOutcomes(int placed, int total, bool gates, PalletizationStatus expected)
    {
        Assert.Equal(expected, EvaluationPolicy.DeriveStatus(placed, total, gates));
    }

    [Fact]
    public void Comparer_HardValidityBeforeEverything()
    {
        var valid = MakeEval(valid: true, placed: 2, gates: false, imbalance: "1/2", free: "1/2");
        var invalid = MakeEval(valid: false, placed: 4, gates: true, imbalance: "0", free: "0");
        AssertBetter(valid, invalid);
    }

    [Fact]
    public void Comparer_MorePlacedItemsBeforeGates()
    {
        var morePlacedBelowGates = MakeEval(placed: 4, gates: false, perimeter: "1", top: "1", imbalance: "1", free: "1");
        var fewerPlacedWithinGates = MakeEval(placed: 3, gates: true, imbalance: "0", free: "0");
        AssertBetter(morePlacedBelowGates, fewerPlacedWithinGates);
    }

    [Fact]
    public void Comparer_GatesBeforeImbalanceAndFreeSpace()
    {
        var withinGates = MakeEval(gates: true, imbalance: "9/10", free: "9/10");
        var belowGates = MakeEval(gates: false, imbalance: "0", free: "0");
        AssertBetter(withinGates, belowGates);
    }

    [Fact]
    public void Comparer_ImbalanceBeforeFreeSpace()
    {
        var balanced = MakeEval(gates: true, imbalance: "1/10", free: "9/10");
        var unbalanced = MakeEval(gates: true, imbalance: "2/10", free: "1/10");
        AssertBetter(balanced, unbalanced);
    }

    [Fact]
    public void Comparer_WorstFreeSpaceThenTieBreak()
    {
        var lowerFreeSpace = MakeEval(gates: true, imbalance: "1/10", free: "2/10");
        var higherFreeSpace = MakeEval(gates: true, imbalance: "1/10", free: "3/10");
        AssertBetter(lowerFreeSpace, higherFreeSpace);

        var tieA = MakeEval(gates: true, imbalance: "1/10", free: "2/10", tie: "a");
        var tieB = MakeEval(gates: true, imbalance: "1/10", free: "2/10", tie: "b");
        AssertBetter(tieA, tieB);
        Assert.Equal(0, SolutionComparer.Instance.Compare(tieA, MakeEval(gates: true, imbalance: "1/10", free: "2/10", tie: "a")));
    }

    [Fact]
    public void Comparer_BelowGates_PerimeterFirst()
    {
        var lowPerimeter = MakeEval(gates: false, perimeter: "1/10", top: "9/10", imbalance: "9/10", free: "9/10");
        var lowTop = MakeEval(gates: false, perimeter: "2/10", top: "0", imbalance: "0", free: "0");
        AssertBetter(lowPerimeter, lowTop);
    }

    [Fact]
    public void Comparer_BelowGates_TopThenImbalanceThenFreeSpaceThenTie()
    {
        var lowTop = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "9/10", free: "9/10");
        var highTop = MakeEval(gates: false, perimeter: "1/10", top: "2/10", imbalance: "0", free: "0");
        AssertBetter(lowTop, highTop);

        var balanced = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "1/10", free: "9/10");
        var unbalanced = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "2/10", free: "1/10");
        AssertBetter(balanced, unbalanced);

        var lessFree = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "1/10", free: "2/10");
        var moreFree = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "1/10", free: "3/10");
        AssertBetter(lessFree, moreFree);

        var tieA = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "1/10", free: "2/10", tie: "a");
        var tieB = MakeEval(gates: false, perimeter: "1/10", top: "1/10", imbalance: "1/10", free: "2/10", tie: "b");
        AssertBetter(tieA, tieB);
    }

    [Fact]
    public void Policy_TopGateIsCheckedPerUsedPallet_EmptyPalletIsIgnored()
    {
        var p1 = TestHelpers.Pallet("p1", 1000, 1000, 1000);
        var p2 = TestHelpers.Pallet("p2", 1000, 1000, 1000);
        var types = new[]
        {
            TestHelpers.Type("ta1", 500, 1000, 1000),
            TestHelpers.Type("ta2", 500, 1000, 500),
        };
        var items = new[] { TestHelpers.Item("a1", "ta1"), TestHelpers.Item("a2", "ta2") };
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(p1, new[] { TestHelpers.Place("a1", "p1", 0, 0, 0), TestHelpers.Place("a2", "p1", 500, 0, 0) }),
                new PalletLayout(p2, Array.Empty<Placement>()),
            },
            Array.Empty<ItemId>());

        var strictSettings = TestHelpers.DefaultSettings(topDeviationMax: Ratio.Create(1, 4));
        var strictProblem = TestHelpers.Problem(new[] { p1, p2 }, types, items, strictSettings);
        var strictMeasurements = new LayoutAnalyzer().Analyze(layout, strictProblem);
        var strictValidation = new LayoutValidator().Validate(layout, strictProblem, RuleSet.Default);
        Assert.True(strictValidation.IsValid);
        var strictEvaluation = new EvaluationPolicy().Evaluate(layout, strictValidation, strictMeasurements, strictProblem);

        Assert.False(strictEvaluation.WithinToleranceGates);
        var violation = Assert.Single(strictEvaluation.GateViolations);
        Assert.Equal(new PalletId("p1"), violation.PalletId);
        Assert.Equal(GateNames.TopDeviation, violation.Gate);
        Assert.Equal(Ratio.Create(1, 2), violation.Actual);
        Assert.Equal(Ratio.Create(1, 4), violation.Limit);
        Assert.Equal(PalletizationStatus.SolvedBelowTolerance, strictEvaluation.Status);
        Assert.Equal(1, strictEvaluation.Aggregate.UsedPalletCount);
        Assert.True(strictEvaluation.PalletMetrics[1].IsEmpty);

        var looseSettings = TestHelpers.DefaultSettings(topDeviationMax: Ratio.Create(1, 2));
        var looseProblem = TestHelpers.Problem(new[] { p1, p2 }, types, items, looseSettings);
        var looseEvaluation = new PolicyRunner(looseProblem, layout).Evaluate();
        Assert.True(looseEvaluation.WithinToleranceGates);
        Assert.Empty(looseEvaluation.GateViolations);
        Assert.Equal(PalletizationStatus.Solved, looseEvaluation.Status);
    }

    [Fact]
    public void Policy_PerimeterGate_ExactBoundaryPasses()
    {
        var pallet = TestHelpers.Pallet("p", 1200, 800, 1800);
        var types = new[] { TestHelpers.Type("ta", 600, 400, 500) };
        var items = new[] { TestHelpers.Item("a", "ta") };
        var layout = new FinalLayout(
            new[] { new PalletLayout(pallet, new[] { TestHelpers.Place("a", "p", 0, 0, 0) }) },
            Array.Empty<ItemId>());

        var exactProblem = TestHelpers.Problem(new[] { pallet }, types, items, TestHelpers.DefaultSettings(perimeterMax: Ratio.Create(3, 4)));
        var exact = new PolicyRunner(exactProblem, layout).Evaluate();
        Assert.True(exact.WithinToleranceGates);
        Assert.Equal(PalletizationStatus.Solved, exact.Status);
        Assert.Equal(Ratio.Create(3, 4), exact.Aggregate.WorstPerimeter);

        var strictProblem = TestHelpers.Problem(new[] { pallet }, types, items, TestHelpers.DefaultSettings(perimeterMax: Ratio.Create(7, 10)));
        var strict = new PolicyRunner(strictProblem, layout).Evaluate();
        Assert.False(strict.WithinToleranceGates);
        var violation = Assert.Single(strict.GateViolations);
        Assert.Equal(GateNames.Perimeter, violation.Gate);
        Assert.Equal(Ratio.Create(3, 4), violation.Actual);
        Assert.Equal(Ratio.Create(7, 10), violation.Limit);
        Assert.Equal(PalletizationStatus.SolvedBelowTolerance, strict.Status);
    }

    [Fact]
    public void Policy_PartialPlacement_Statuses()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var types = new[] { TestHelpers.Type("ta", 500, 1000, 500), TestHelpers.Type("tb", 100, 100, 100) };
        var items = new[] { TestHelpers.Item("a", "ta"), TestHelpers.Item("b", "tb") };
        var layout = new FinalLayout(
            new[] { new PalletLayout(pallet, new[] { TestHelpers.Place("a", "p", 0, 0, 0) }) },
            new[] { new ItemId("b") });

        var passingProblem = TestHelpers.Problem(new[] { pallet }, types, items, TestHelpers.DefaultSettings());
        var passing = new PolicyRunner(passingProblem, layout).Evaluate();
        Assert.Equal(PalletizationStatus.PartiallyPlaced, passing.Status);
        Assert.Equal(1, passing.PlacedCount);
        Assert.Equal(2, passing.TotalItemCount);

        var failingProblem = TestHelpers.Problem(new[] { pallet }, types, items, TestHelpers.DefaultSettings(perimeterMax: Ratio.Zero));
        var failing = new PolicyRunner(failingProblem, layout).Evaluate();
        Assert.Equal(PalletizationStatus.PartiallyPlacedBelowTolerance, failing.Status);
        Assert.NotEmpty(failing.GateViolations);
    }

    private sealed class PolicyRunner
    {
        private readonly PalletizationProblem _problem;
        private readonly FinalLayout _layout;

        public PolicyRunner(PalletizationProblem problem, FinalLayout layout)
        {
            _problem = problem;
            _layout = layout;
        }

        public SolutionEvaluation Evaluate()
        {
            var validation = new LayoutValidator().Validate(_layout, _problem, RuleSet.Default);
            var measurements = new LayoutAnalyzer().Analyze(_layout, _problem);
            return new EvaluationPolicy().Evaluate(_layout, validation, measurements, _problem);
        }
    }
}
