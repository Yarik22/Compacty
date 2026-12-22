namespace Compacty.Palletization.Tests;

public class EngineContractTests
{
    private static PalletizationRequest MultiPalletRequest()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1000),
            TestHelpers.Pallet("p2", 1000, 800, 800),
            TestHelpers.Pallet("p3", 600, 800, 800),
        };
        var types = new[] { TestHelpers.Type("t", 200, 200, 200) };
        var items = TestHelpers.ItemsOfType("t", 24, "box");
        var settings = TestHelpers.DefaultSettings(
            maxChunkVolume: 3 * 8_000_000,
            perimeterMax: TestHelpers.R(1, 2),
            topDeviationMax: TestHelpers.R(1, 2),
            topEpsilonMm: 10);
        return TestHelpers.Request(types, items, settings, pallets);
    }

    [Fact]
    public void Solve_IsDeterministic_AcrossRunsAndEngineInstances()
    {
        var request = MultiPalletRequest();
        var first = new PalletizationEngine().Solve(request);
        var second = new PalletizationEngine().Solve(TestHelpers.Request(
            request.ItemTypes, request.Items, request.Settings, request.Pallets, request.Rules));

        Assert.NotEqual(PalletizationStatus.InvalidInput, first.Status);
        Assert.Equal(first.Status, second.Status);
        Assert.Equal(first.Diagnostics, second.Diagnostics);
        Assert.Equal(first.FinalLayout!.AllPlacements.ToArray(), second.FinalLayout!.AllPlacements.ToArray());
        Assert.Equal(first.FinalLayout.Unplaced.ToArray(), second.FinalLayout.Unplaced.ToArray());
        Assert.Equal(first.FinalLayout.Notes.ToArray(), second.FinalLayout.Notes.ToArray());
        Assert.Equal(first.Unplaced.Select(u => (u.ItemId, u.Code, u.Message, u.RejectionCounts.Count)), second.Unplaced.Select(u => (u.ItemId, u.Code, u.Message, u.RejectionCounts.Count)));

        Assert.Equal(first.Evaluation!.Status, second.Evaluation!.Status);
        Assert.Equal(first.Evaluation.WithinToleranceGates, second.Evaluation.WithinToleranceGates);
        Assert.Equal(first.Evaluation.TieBreakKey, second.Evaluation.TieBreakKey);
        Assert.Equal(first.Evaluation.Aggregate, second.Evaluation.Aggregate);
        Assert.Equal(first.Evaluation.PalletMetrics, second.Evaluation.PalletMetrics);
        Assert.Equal(first.Evaluation.GateViolations, second.Evaluation.GateViolations);

        Assert.Equal(
            first.PickingPlan!.Chunks.Select(c => (c.Number, c.TotalVolumeMm3, c.Steps.Count)),
            second.PickingPlan!.Chunks.Select(c => (c.Number, c.TotalVolumeMm3, c.Steps.Count)));
        Assert.Equal(
            first.PickingPlan.Chunks.SelectMany(c => c.Steps).Select(s => (s.InputIndex, s.ItemId, s.PalletId, s.Placement)).ToArray(),
            second.PickingPlan.Chunks.SelectMany(c => c.Steps).Select(s => (s.InputIndex, s.ItemId, s.PalletId, s.Placement)).ToArray());
    }

    [Fact]
    public void DefaultPallet_AndDefaultRules_AreApplied_WhenOmitted()
    {
        var types = new[] { TestHelpers.Type("pad", 600, 400, 300, tags: new[] { "needs-pad" }) };
        var items = new[] { TestHelpers.Item("i1", "pad") };
        var request = new PalletizationRequest(types, items, TestHelpers.DefaultSettings());

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        TestHelpers.AssertValid(result, request);
        var palletLayout = Assert.Single(result.FinalLayout!.Pallets);
        Assert.Equal(new PalletId("pallet-1"), palletLayout.Pallet.Id);
        Assert.Equal(1200, palletLayout.Pallet.Width);
        Assert.Equal(800, palletLayout.Pallet.Depth);
        Assert.Equal(1800, palletLayout.Pallet.MaxHeight);

        var note = Assert.Single(result.FinalLayout.Notes);
        Assert.Equal(NoteKind.Pad, note.Kind);
        Assert.Equal(new ItemId("i1"), note.RelatedItemId);
        Assert.Equal(new PalletId("pallet-1"), note.PalletId);
        Assert.Single(result.PickingPlan!.Chunks.SelectMany(c => c.Steps).Single().Notes);
    }

    [Fact]
    public void EmptyItemList_ReturnsSolvedWithEmptyLayout()
    {
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };
        var request = TestHelpers.Request(new[] { TestHelpers.Type("t", 100, 100, 100) }, Array.Empty<Item>(), pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Empty(result.InputErrors);
        TestHelpers.AssertValid(result, request);
        Assert.Equal(0, result.Evaluation!.PlacedCount);
        Assert.Equal(0, result.Evaluation.TotalItemCount);
        Assert.True(result.Evaluation.WithinToleranceGates);
        Assert.Empty(result.Evaluation.Violations);
        Assert.Empty(result.Evaluation.GateViolations);
        Assert.Equal(0, result.Evaluation.Aggregate.UsedPalletCount);
        Assert.Null(result.Evaluation.Aggregate.WorstPerimeter);
        Assert.Null(result.Evaluation.Aggregate.WorstTopDeviation);
        Assert.Null(result.Evaluation.Aggregate.WorstFreeSpace);
        Assert.Null(result.Evaluation.Aggregate.Imbalance);
        Assert.Null(result.Evaluation.Aggregate.MinOccupancy);
        Assert.Null(result.Evaluation.Aggregate.MaxOccupancy);

        var palletLayout = Assert.Single(result.FinalLayout!.Pallets);
        Assert.True(palletLayout.IsEmpty);
        Assert.Empty(result.FinalLayout.Unplaced);
        Assert.Empty(result.Unplaced);
        Assert.Empty(result.PickingPlan!.Chunks);
        Assert.Empty(result.PickingPlan.Notes);
        Assert.Equal(0, result.PickingPlan.ItemCount);
        Assert.Equal(0, result.Diagnostics!.ItemsProcessed);
        Assert.Equal(0, result.Diagnostics.CandidatesEvaluated);
        Assert.Equal(0, result.Diagnostics.CandidatesAccepted);
    }

    [Fact]
    public void InvalidInput_NullRequest_IsReported()
    {
        var result = new PalletizationEngine().Solve(null);

        Assert.Equal(PalletizationStatus.InvalidInput, result.Status);
        Assert.Null(result.FinalLayout);
        Assert.Null(result.Evaluation);
        Assert.Null(result.PickingPlan);
        Assert.Null(result.Diagnostics);
        Assert.Empty(result.Unplaced);
        var error = Assert.Single(result.InputErrors);
        Assert.Equal(InputErrorCodes.NullRequest, error.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public void InvalidInput_MissingCollectionsAndSettings_AreAllReported()
    {
        var request = new PalletizationRequest(null!, null!, null!);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.InvalidInput, result.Status);
        Assert.Null(result.FinalLayout);
        Assert.Null(result.Evaluation);
        Assert.Null(result.PickingPlan);
        Assert.Null(result.Diagnostics);
        Assert.Empty(result.Unplaced);
        Assert.Contains(result.InputErrors, e => e.Code == InputErrorCodes.MissingItemTypes);
        Assert.Contains(result.InputErrors, e => e.Code == InputErrorCodes.MissingItems);
        Assert.Contains(result.InputErrors, e => e.Code == InputErrorCodes.MissingSettings);
    }

    [Fact]
    public void InvalidInput_PalletErrors_AreReported()
    {
        var types = new[] { TestHelpers.Type("t", 100, 100, 100) };
        var items = new[] { TestHelpers.Item("i1", "t") };

        var empty = new PalletizationEngine().Solve(TestHelpers.Request(types, items, pallets: Array.Empty<PalletSpec>()));
        Assert.Equal(PalletizationStatus.InvalidInput, empty.Status);
        Assert.Contains(empty.InputErrors, e => e.Code == InputErrorCodes.EmptyPallets);

        var duplicate = new PalletizationEngine().Solve(TestHelpers.Request(
            types, items, pallets: new[] { TestHelpers.Pallet("p"), TestHelpers.Pallet("p") }));
        Assert.Equal(PalletizationStatus.InvalidInput, duplicate.Status);
        Assert.Contains(duplicate.InputErrors, e => e.Code == InputErrorCodes.DuplicatePalletId);

        var nullPalletRequest = new PalletizationRequest(
            types, items, TestHelpers.DefaultSettings(), new PalletSpec[] { null! });
        var nullPallet = new PalletizationEngine().Solve(nullPalletRequest);
        Assert.Equal(PalletizationStatus.InvalidInput, nullPallet.Status);
        Assert.Contains(nullPallet.InputErrors, e => e.Code == InputErrorCodes.NullPallet);
    }

    [Fact]
    public void InvalidInput_ItemAndTypeErrors_AreReported()
    {
        var types = new[] { TestHelpers.Type("t", 100, 100, 100) };
        var items = new[] { TestHelpers.Item("i1", "t") };

        var duplicateItems = new PalletizationEngine().Solve(TestHelpers.Request(
            types, new[] { TestHelpers.Item("i1", "t"), TestHelpers.Item("i1", "t") }));
        Assert.Equal(PalletizationStatus.InvalidInput, duplicateItems.Status);
        Assert.Contains(duplicateItems.InputErrors, e => e.Code == InputErrorCodes.DuplicateItemId);

        var duplicateTypes = new PalletizationEngine().Solve(TestHelpers.Request(
            new[] { TestHelpers.Type("t", 100, 100, 100), TestHelpers.Type("t", 200, 200, 200) },
            items));
        Assert.Equal(PalletizationStatus.InvalidInput, duplicateTypes.Status);
        Assert.Contains(duplicateTypes.InputErrors, e => e.Code == InputErrorCodes.DuplicateItemTypeId);

        var unknownType = new PalletizationEngine().Solve(TestHelpers.Request(
            types, new[] { TestHelpers.Item("i1", "missing") }));
        Assert.Equal(PalletizationStatus.InvalidInput, unknownType.Status);
        Assert.Contains(unknownType.InputErrors, e => e.Code == InputErrorCodes.UnknownItemType);

        var nullElements = new PalletizationEngine().Solve(new PalletizationRequest(
            new ItemType[] { null! },
            new Item[] { null! },
            TestHelpers.DefaultSettings()));
        Assert.Equal(PalletizationStatus.InvalidInput, nullElements.Status);
        Assert.Contains(nullElements.InputErrors, e => e.Code == InputErrorCodes.NullItemType);
        Assert.Contains(nullElements.InputErrors, e => e.Code == InputErrorCodes.NullItem);

        // Several errors are collected in one pass.
        var combined = new PalletizationEngine().Solve(new PalletizationRequest(
            new[] { TestHelpers.Type("t", 100, 100, 100), null!, TestHelpers.Type("t", 100, 100, 100) },
            new[] { TestHelpers.Item("i1", "missing"), TestHelpers.Item("i1", "t"), null! },
            TestHelpers.DefaultSettings(),
            new[] { TestHelpers.Pallet("p"), TestHelpers.Pallet("p") }));
        Assert.Equal(PalletizationStatus.InvalidInput, combined.Status);
        Assert.Contains(combined.InputErrors, e => e.Code == InputErrorCodes.NullItemType);
        Assert.Contains(combined.InputErrors, e => e.Code == InputErrorCodes.DuplicateItemTypeId);
        Assert.Contains(combined.InputErrors, e => e.Code == InputErrorCodes.UnknownItemType);
        Assert.Contains(combined.InputErrors, e => e.Code == InputErrorCodes.DuplicateItemId);
        Assert.Contains(combined.InputErrors, e => e.Code == InputErrorCodes.NullItem);
        Assert.Contains(combined.InputErrors, e => e.Code == InputErrorCodes.DuplicatePalletId);
    }

    [Fact]
    public void PadNoteRule_DoesNotAnnotateUnplacedItems()
    {
        var types = new[] { TestHelpers.Type("huge", 2000, 2000, 2000, tags: new[] { "needs-pad" }) };
        var items = new[] { TestHelpers.Item("i1", "huge") };
        var request = TestHelpers.Request(types, items);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(0, result.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(result, request);
        Assert.Empty(result.FinalLayout!.Notes);
        Assert.Empty(result.PickingPlan!.Notes);
        Assert.Empty(result.PickingPlan.Chunks);
        Assert.Equal(UnplacedReasonCode.NoAdmissiblePosition, Assert.Single(result.Unplaced).Code);
    }

    [Fact]
    public void CustomNoteRule_AndFailingFinalRule_AreApplied()
    {
        var types = new[] { TestHelpers.Type("t", 100, 100, 100) };
        var items = new[] { TestHelpers.Item("i1", "t") };
        var rules = new RuleSet(
            new IPlacementRule[] { new OrientationRule(), new SupportRule() },
            new IFinalLayoutRule[] { new RejectAllFinalRule() },
            new INoteRule[] { new GeneralNoteRule() });
        var request = TestHelpers.Request(types, items, rules: rules);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        Assert.False(result.Evaluation.HardConstraintsValid);
        Assert.Contains(result.Evaluation.Violations, v => v.Code == "FinalRule:reject-all:Rejected");

        var note = Assert.Single(result.FinalLayout!.Notes);
        Assert.Equal(NoteKind.General, note.Kind);
        Assert.Null(note.RelatedItemId);
        Assert.Equal("general-note", note.SourceRuleId);
        Assert.Equal(note, Assert.Single(result.PickingPlan!.Notes));
    }

    [Fact]
    public void PreCancelledToken_ReturnsCancelled()
    {
        var request = TestHelpers.Request(
            new[] { TestHelpers.Type("t", 100, 100, 100) },
            new[] { TestHelpers.Item("i1", "t") });
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = new PalletizationEngine().Solve(request, cts.Token);

        Assert.Equal(PalletizationStatus.Cancelled, result.Status);
        Assert.Null(result.FinalLayout);
        Assert.Null(result.Evaluation);
        Assert.Null(result.PickingPlan);
        Assert.Null(result.Diagnostics);
        Assert.Empty(result.Unplaced);
        Assert.Empty(result.InputErrors);
    }

    [Fact]
    public void OperationCanceledInsideOptimizer_ReturnsCancelled()
    {
        var request = TestHelpers.Request(
            new[] { TestHelpers.Type("t", 100, 100, 100) },
            new[] { TestHelpers.Item("i1", "t") });

        var result = new PalletizationEngine(new CancellingOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.Cancelled, result.Status);
        Assert.Null(result.FinalLayout);
        Assert.Null(result.Evaluation);
        Assert.Null(result.PickingPlan);
        Assert.Null(result.Diagnostics);
        Assert.Empty(result.InputErrors);
    }

    [Fact]
    public void CustomOptimizer_IsInjected_AndResultFlowsThroughPipeline()
    {
        var types = new[] { TestHelpers.Type("t", 100, 100, 100) };
        var items = new[] { TestHelpers.Item("i1", "t"), TestHelpers.Item("i2", "t") };
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };
        var placement = TestHelpers.Place("i1", "p", 0, 0, 0);
        var diagnostics = new OptimizationDiagnostics(CandidatesEvaluated: 7, CandidatesAccepted: 1, ItemsProcessed: 2);
        var solution = new PlacementSolution(
            new[] { placement },
            new[] { new UnplacedItem(new ItemId("i2"), UnplacedReasonCode.NoAdmissiblePosition, "test reason", new Dictionary<string, int> { ["bounds"] = 1 }) },
            diagnostics);
        var optimizer = new StubOptimizer(solution);
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine(optimizer).Solve(request);

        Assert.Equal(1, optimizer.Calls);
        Assert.NotNull(optimizer.LastProblem);
        Assert.Single(optimizer.LastProblem!.Pallets);
        Assert.Same(RuleSet.Default, optimizer.LastRules);
        Assert.Equal(diagnostics, result.Diagnostics);
        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        Assert.True(result.Evaluation.HardConstraintsValid);
        Assert.Equal(placement, Assert.Single(result.FinalLayout!.AllPlacements));
        Assert.Equal(new[] { new ItemId("i2") }, result.FinalLayout.Unplaced.ToArray());
        Assert.Equal("test reason", Assert.Single(result.Unplaced).Message);
        var step = Assert.Single(Assert.Single(result.PickingPlan!.Chunks).Steps);
        Assert.Equal(new ItemId("i1"), step.ItemId);
        Assert.Equal(new PalletId("p"), step.PalletId);
    }

    [Fact]
    public void CustomOptimizer_GateViolationOnOneOfTwoUsedPallets()
    {
        var types = new[]
        {
            TestHelpers.Type("full", 500, 1000, 1000, OrientationSet.From(Orientation.WDH)),
            TestHelpers.Type("half", 500, 1000, 500, OrientationSet.From(Orientation.WDH)),
        };
        var items = new[]
        {
            TestHelpers.Item("a1", "full"),
            TestHelpers.Item("a2", "full"),
            TestHelpers.Item("b1", "full"),
            TestHelpers.Item("b2", "half"),
        };
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1000, 1000, 1000),
            TestHelpers.Pallet("p2", 1000, 1000, 1000),
        };
        var solution = new PlacementSolution(
            new[]
            {
                TestHelpers.Place("a1", "p1", 0, 0, 0),
                TestHelpers.Place("a2", "p1", 500, 0, 0),
                TestHelpers.Place("b1", "p2", 0, 0, 0),
                TestHelpers.Place("b2", "p2", 500, 0, 0),
            },
            Array.Empty<UnplacedItem>(),
            new OptimizationDiagnostics(4, 4, 4));
        var settings = TestHelpers.DefaultSettings(topDeviationMax: TestHelpers.R(1, 10));
        var request = TestHelpers.Request(types, items, settings, pallets);

        var result = new PalletizationEngine(new StubOptimizer(solution)).Solve(request);

        Assert.Equal(PalletizationStatus.SolvedBelowTolerance, result.Status);
        Assert.Equal(4, result.Evaluation!.PlacedCount);
        Assert.True(result.Evaluation.HardConstraintsValid);
        Assert.False(result.Evaluation.WithinToleranceGates);
        TestHelpers.AssertValid(result, request);

        var violation = Assert.Single(result.Evaluation.GateViolations);
        Assert.Equal(new PalletId("p2"), violation.PalletId);
        Assert.Equal(GateNames.TopDeviation, violation.Gate);
        Assert.Equal(TestHelpers.R(1, 2), violation.Actual);
        Assert.Equal(TestHelpers.R(1, 10), violation.Limit);
        Assert.Equal(2, result.Evaluation.Aggregate.UsedPalletCount);
    }
}
