namespace Compacty.Palletization.Tests;

/// <summary>Integration scenarios TS-01 ... TS-09 from REQUIREMENTS.md.</summary>
public class ScenarioTests
{
    private static readonly OrientationSet WdhOnly = OrientationSet.From(Orientation.WDH);

    // TS-01: identical boxes tile the pallet exactly (2 x 2 x 2 of 600 x 400 x 500 in 1200 x 800 x 1000).
    [Fact]
    public void TS01_IdenticalBoxes_FillPalletExactly()
    {
        var types = new[] { TestHelpers.Type("box", 600, 400, 500) };
        var items = TestHelpers.ItemsOfType("box", 8);
        var pallets = new[] { TestHelpers.Pallet("p", 1200, 800, 1000) };
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Empty(result.FinalLayout!.Unplaced);
        Assert.Empty(result.Unplaced);
        Assert.Equal(8, result.Evaluation!.PlacedCount);
        Assert.Equal(8, result.Evaluation.TotalItemCount);
        Assert.True(result.Evaluation.HardConstraintsValid);
        Assert.True(result.Evaluation.WithinToleranceGates);
        TestHelpers.AssertValid(result, request);

        var metrics = Assert.Single(result.Evaluation.PalletMetrics);
        Assert.Equal(8, metrics.ItemCount);
        Assert.Equal(Ratio.One, metrics.Occupancy);
        Assert.Equal(Ratio.Zero, metrics.FreeSpace);
        Assert.Equal(Ratio.Zero, metrics.Perimeter!.Worst);
        Assert.Equal(Ratio.Zero, metrics.Perimeter.Average);
        Assert.Equal(Ratio.Zero, metrics.TopSurface!.Deviation);
        Assert.Equal(0, metrics.TopSurface.MaxDropMm);
        Assert.Equal(1000, metrics.TopSurface.TopHeightMm);

        var aggregate = result.Evaluation.Aggregate;
        Assert.Equal(1, aggregate.UsedPalletCount);
        Assert.Equal(Ratio.Zero, aggregate.WorstPerimeter);
        Assert.Equal(Ratio.Zero, aggregate.WorstTopDeviation);
        Assert.Equal(Ratio.Zero, aggregate.WorstFreeSpace);
        Assert.Equal(Ratio.Zero, aggregate.Imbalance);

        Assert.Equal(8, result.PickingPlan!.ItemCount);
        var chunk = Assert.Single(result.PickingPlan.Chunks);
        Assert.Equal(960_000_000L, chunk.TotalVolumeMm3);
        Assert.Equal(8, chunk.Steps.Count);
        Assert.Equal(8, result.Diagnostics!.CandidatesAccepted);
    }

    // TS-02: boxes of different sizes all fit on the default pallet.
    [Fact]
    public void TS02_MixedBoxSizes_AllPlacedAndValid()
    {
        var types = new[]
        {
            TestHelpers.Type("a", 600, 400, 300),
            TestHelpers.Type("b", 400, 300, 200),
            TestHelpers.Type("c", 500, 500, 500),
        };
        var items = new List<Item>();
        items.AddRange(TestHelpers.ItemsOfType("a", 3, "a"));
        items.AddRange(TestHelpers.ItemsOfType("b", 3, "b"));
        items.AddRange(TestHelpers.ItemsOfType("c", 2, "c"));
        var request = TestHelpers.Request(types, items);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(8, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        Assert.Empty(result.FinalLayout!.Unplaced);
        TestHelpers.AssertValid(result, request);
        Assert.Equal(items.Select(i => i.Id).ToArray(), TestHelpers.PickedItemIds(result).ToArray());
    }

    // TS-03: allowed orientation sets are respected, including per-instance overrides.
    [Fact]
    public void TS03_OrientationRestrictions_AreRespected()
    {
        var types = new[]
        {
            TestHelpers.Type("upright", 300, 200, 100, OrientationSet.Upright),
            TestHelpers.Type("wdh", 300, 200, 100, WdhOnly),
        };
        var items = new[]
        {
            TestHelpers.Item("i1", "upright"),
            TestHelpers.Item("i2", "wdh"),
            TestHelpers.Item("i3", "upright", WdhOnly),
            TestHelpers.Item("i4", "wdh", OrientationSet.From(Orientation.DWH)),
        };
        var request = TestHelpers.Request(types, items);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(4, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        TestHelpers.AssertValid(result, request);

        var placements = result.FinalLayout!.AllPlacements.ToDictionary(p => p.ItemId);
        Assert.True(OrientationSet.Upright.Contains(placements[new ItemId("i1")].Orientation));
        Assert.Equal(Orientation.WDH, placements[new ItemId("i2")].Orientation);
        Assert.Equal(Orientation.WDH, placements[new ItemId("i3")].Orientation);
        Assert.Equal(Orientation.DWH, placements[new ItemId("i4")].Orientation);
    }

    // TS-04: informational pad notes do not change geometry, metrics or the layout.
    [Fact]
    public void TS04_PadNotes_DoNotChangeLayout_AndFollowItemsIntoPicking()
    {
        var types = new[]
        {
            TestHelpers.Type("pad", 400, 300, 200, tags: new[] { "needs-pad" }),
            TestHelpers.Type("plain", 400, 300, 200),
        };
        var items = new[]
        {
            TestHelpers.Item("i1", "pad"),
            TestHelpers.Item("i2", "plain", tags: new[] { "needs-pad" }),
            TestHelpers.Item("i3", "plain"),
        };

        var withNotesRequest = TestHelpers.Request(types, items);
        var withoutNotesRequest = TestHelpers.Request(
            types,
            items,
            rules: new RuleSet(new IPlacementRule[] { new OrientationRule(), new SupportRule() }));

        var engine = new PalletizationEngine();
        var withNotes = engine.Solve(withNotesRequest);
        var withoutNotes = engine.Solve(withoutNotesRequest);

        Assert.Equal(PalletizationStatus.Solved, withNotes.Status);
        Assert.Equal(PalletizationStatus.Solved, withoutNotes.Status);
        Assert.Equal(3, withNotes.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(withNotes, withNotesRequest);
        TestHelpers.AssertValid(withoutNotes, withoutNotesRequest);

        // Same placement geometry and metrics with and without the note rule.
        Assert.Equal(
            withoutNotes.FinalLayout!.AllPlacements.ToArray(),
            withNotes.FinalLayout!.AllPlacements.ToArray());
        Assert.Equal(withoutNotes.Evaluation!.TieBreakKey, withNotes.Evaluation!.TieBreakKey);
        Assert.Equal(withoutNotes.Evaluation.Aggregate, withNotes.Evaluation.Aggregate);
        Assert.Equal(withoutNotes.Evaluation.PalletMetrics.Count, withNotes.Evaluation.PalletMetrics.Count);
        for (var i = 0; i < withNotes.Evaluation.PalletMetrics.Count; i++)
        {
            var expected = withoutNotes.Evaluation.PalletMetrics[i];
            var actual = withNotes.Evaluation.PalletMetrics[i];
            Assert.Equal(expected.Pallet.Id, actual.Pallet.Id);
            Assert.Equal(expected.ItemCount, actual.ItemCount);
            Assert.Equal(expected.OccupiedVolumeMm3, actual.OccupiedVolumeMm3);
            Assert.Equal(expected.BoundingVolumeMm3, actual.BoundingVolumeMm3);
            Assert.Equal(expected.Occupancy, actual.Occupancy);
            Assert.Equal(expected.FreeSpace, actual.FreeSpace);
            Assert.Equal(expected.Perimeter, actual.Perimeter);
            Assert.Equal(expected.TopSurface, actual.TopSurface);
        }

        Assert.Equal(withoutNotes.Diagnostics, withNotes.Diagnostics);

        // Notes exist only for placed tagged items (i1 by type, i2 by instance tag, i3 has no tag).
        Assert.Equal(2, withNotes.FinalLayout.Notes.Count);
        Assert.All(withNotes.FinalLayout.Notes, note =>
        {
            Assert.Equal(NoteKind.Pad, note.Kind);
            Assert.Equal(PadNoteRule.RuleId, note.SourceRuleId);
            Assert.NotNull(note.PalletId);
            Assert.Contains(note.RelatedItemId!.Value.Value, note.Text);
        });
        Assert.Equal(
            new[] { new ItemId("i1"), new ItemId("i2") },
            withNotes.FinalLayout.Notes.Select(n => n.RelatedItemId!.Value).OrderBy(id => id.Value).ToArray());

        // The note rule does not add notes in the rule set without note rules.
        Assert.Empty(withoutNotes.FinalLayout.Notes);
        Assert.Empty(withoutNotes.PickingPlan!.Notes);

        // Picking plan carries all notes and attaches them to the related item steps.
        var plan = withNotes.PickingPlan!;
        Assert.Equal(2, plan.Notes.Count);
        var steps = plan.Chunks.SelectMany(c => c.Steps).ToDictionary(s => s.ItemId);
        var note1 = Assert.Single(steps[new ItemId("i1")].Notes);
        Assert.Equal(new ItemId("i1"), note1.RelatedItemId);
        var note2 = Assert.Single(steps[new ItemId("i2")].Notes);
        Assert.Equal(new ItemId("i2"), note2.RelatedItemId);
        Assert.Empty(steps[new ItemId("i3")].Notes);
    }

    // TS-05: pallets with different allowed heights; every item stays within its pallet's height limit.
    [Fact]
    public void TS05_PalletsWithDifferentHeights_AllRespectTheirLimits()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1000, 1000, 400),
            TestHelpers.Pallet("p2", 1000, 1000, 700),
            TestHelpers.Pallet("p3", 1000, 1000, 1000),
        };
        var types = new[] { TestHelpers.Type("t", 400, 400, 300) };
        var items = TestHelpers.ItemsOfType("t", 6);
        var request = TestHelpers.Request(types, items, pallets: pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(6, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        TestHelpers.AssertValid(result, request);

        Assert.Equal(3, result.FinalLayout!.Pallets.Count);
        Assert.Contains(result.FinalLayout.Pallets, p => !p.IsEmpty);

        foreach (var palletLayout in result.FinalLayout.Pallets)
        {
            foreach (var placement in palletLayout.Placements)
            {
                var size = types.Single(t => t.Id == new ItemTypeId("t")).Size;
                var box = OrientationGeometry.Place(size, placement.Orientation, placement.Origin);
                Assert.True(
                    box.MaxZ <= palletLayout.Pallet.MaxHeight,
                    $"Item '{placement.ItemId}' reaches z={box.MaxZ} above pallet '{palletLayout.Pallet.Id}' height {palletLayout.Pallet.MaxHeight}.");
            }
        }

        var p1 = result.Evaluation.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p1"));
        Assert.True(p1.TopSurface is null || p1.TopSurface.TopHeightMm <= 400);
    }

    // TS-06: mixed sizes, support threshold with tolerance, a custom rule and pad notes.
    [Fact]
    public void TS06_ComplexMix_WithSupportCustomRuleAndNotes()
    {
        var types = new[]
        {
            TestHelpers.Type("big", 500, 400, 300),
            TestHelpers.Type("fragile", 300, 300, 200, OrientationSet.Upright),
            TestHelpers.Type("padded", 200, 200, 200, tags: new[] { "needs-pad" }),
        };
        var items = new[]
        {
            TestHelpers.Item("b1", "big"),
            TestHelpers.Item("f1", "fragile", tags: new[] { "floor-only" }),
            TestHelpers.Item("p1", "padded"),
            TestHelpers.Item("b2", "big"),
            TestHelpers.Item("f2", "fragile", tags: new[] { "floor-only" }),
            TestHelpers.Item("p2", "padded"),
            TestHelpers.Item("b3", "big"),
            TestHelpers.Item("f3", "fragile", tags: new[] { "floor-only" }),
            TestHelpers.Item("p3", "padded"),
            TestHelpers.Item("b4", "big"),
        };
        var floorRule = new FloorOnlyRule("floor-only");
        var rules = new RuleSet(
            new IPlacementRule[] { new OrientationRule(), new SupportRule(), floorRule },
            noteRules: new INoteRule[] { new PadNoteRule() });
        var settings = TestHelpers.DefaultSettings(
            overhangToleranceMm: 10,
            heightToleranceMm: 10,
            minSupportRatio: TestHelpers.R(4, 5),
            supportTolerance: TestHelpers.R(1, 10),
            topEpsilonMm: 50);
        var pallets = new[] { TestHelpers.Pallet("p", 1200, 900, 1000) };
        var request = TestHelpers.Request(types, items, settings, pallets, rules);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(items.Length, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        TestHelpers.AssertValid(result, request);
        Assert.True(floorRule.Evaluations > 0);

        var placements = result.FinalLayout!.AllPlacements.ToDictionary(p => p.ItemId);
        foreach (var floorItem in new[] { "f1", "f2", "f3" })
        {
            Assert.Equal(0, placements[new ItemId(floorItem)].Origin.Z);
        }

        // The last big item is stacked on top of supported items, so support is exercised above the floor.
        Assert.True(placements[new ItemId("b4")].Origin.Z > 0);

        Assert.Equal(3, result.FinalLayout.Notes.Count);
        var pickedSteps = result.PickingPlan!.Chunks.SelectMany(c => c.Steps).ToDictionary(s => s.ItemId);
        Assert.Single(pickedSteps[new ItemId("p1")].Notes);
        Assert.Single(pickedSteps[new ItemId("p2")].Notes);
        Assert.Single(pickedSteps[new ItemId("p3")].Notes);
    }

    // TS-07: partial placement; oversized and non-fitting items are reported with reasons and counters.
    [Fact]
    public void TS07_PartialPlacement_ReportsUnplacedWithReasons()
    {
        var types = new[]
        {
            TestHelpers.Type("tall", 600, 600, 1000, WdhOnly),
            TestHelpers.Type("huge", 1200, 1200, 1200, WdhOnly),
            TestHelpers.Type("tall2", 600, 600, 1000, WdhOnly),
        };
        var items = new[]
        {
            TestHelpers.Item("i1", "tall"),
            TestHelpers.Item("i2", "huge"),
            TestHelpers.Item("i3", "tall2"),
        };
        var settings = TestHelpers.DefaultSettings();
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };
        var request = TestHelpers.Request(types, items, settings, pallets);

        var result = new PalletizationEngine().Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        Assert.Equal(3, result.Evaluation.TotalItemCount);
        TestHelpers.AssertValid(result, request);

        Assert.Equal(new[] { new ItemId("i2"), new ItemId("i3") }, result.FinalLayout!.Unplaced.ToArray());
        Assert.Equal(2, result.Unplaced.Count);
        Assert.Equal(new ItemId("i2"), result.Unplaced[0].ItemId);
        Assert.Equal(UnplacedReasonCode.NoAdmissiblePosition, result.Unplaced[0].Code);
        Assert.True(result.Unplaced[0].RejectionCounts["bounds"] > 0);
        Assert.False(string.IsNullOrWhiteSpace(result.Unplaced[0].Message));

        Assert.Equal(new ItemId("i3"), result.Unplaced[1].ItemId);
        Assert.Equal(UnplacedReasonCode.NoAdmissiblePosition, result.Unplaced[1].Code);
        Assert.True(result.Unplaced[1].RejectionCounts["height"] > 0);
        Assert.True(result.Unplaced[1].RejectionCounts["overlap"] > 0);
        Assert.False(string.IsNullOrWhiteSpace(result.Unplaced[1].Message));

        Assert.Equal(new[] { new ItemId("i1") }, TestHelpers.PickedItemIds(result).ToArray());
        var chunk = Assert.Single(result.PickingPlan!.Chunks);
        var step = Assert.Single(chunk.Steps);
        Assert.Equal(0, step.InputIndex);
        Assert.Equal(new ItemId("i1"), step.ItemId);
    }

    // TS-08 (a): three pallets of different sizes, balanced filling shares, common chunk stream.
    [Fact]
    public void TS08a_MultiplePallets_BalancedSharesAndCommonChunkStream()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1200, 800, 1000),
            TestHelpers.Pallet("p2", 1000, 800, 800),
            TestHelpers.Pallet("p3", 600, 800, 800),
        };
        var types = new[] { TestHelpers.Type("t", 200, 200, 200) };
        var items = TestHelpers.ItemsOfType("t", 24, "box");
        var itemVolume = 200L * 200 * 200;
        var settings = TestHelpers.DefaultSettings(maxChunkVolume: 3 * itemVolume);
        var request = TestHelpers.Request(types, items, settings, pallets);

        // The balanced all-pallets scenario is a property of the explicit beam strategy; the
        // default surface-aware optimizer is allowed to use fewer than all passed pallets.
        var result = new PalletizationEngine(new BeamSearchOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.Solved, result.Status);
        Assert.Equal(24, result.Evaluation!.PlacedCount);
        Assert.Empty(result.Unplaced);
        TestHelpers.AssertValid(result, request);

        // All passed pallets are present in the layout and used; shares are balanced.
        Assert.Equal(3, result.FinalLayout!.Pallets.Count);
        Assert.All(result.FinalLayout.Pallets, p => Assert.False(p.IsEmpty));
        var aggregate = result.Evaluation.Aggregate;
        Assert.Equal(3, aggregate.UsedPalletCount);
        Assert.Equal(aggregate.MaxOccupancy - aggregate.MinOccupancy, aggregate.Imbalance);
        Assert.True(aggregate.Imbalance < TestHelpers.R(1, 40), $"Imbalance {aggregate.Imbalance} is too large.");
        Assert.All(result.Evaluation.PalletMetrics, m => Assert.True(m.IsUsed));
        Assert.Equal(
            result.Evaluation.PalletMetrics.Max(m => m.FreeSpace!.Value),
            aggregate.WorstFreeSpace);

        // One common stream: 24 placed items, chunks of 3 in original input order, spanning pallets.
        var plan = result.PickingPlan!;
        Assert.Equal(8, plan.Chunks.Count);
        Assert.Equal(24, plan.ItemCount);

        var expectedOrder = items.Select(i => i.Id).ToArray();
        var pickedOrder = new List<ItemId>();
        for (var i = 0; i < plan.Chunks.Count; i++)
        {
            var chunk = plan.Chunks[i];
            Assert.Equal(i + 1, chunk.Number);
            Assert.Equal(3, chunk.Steps.Count);
            Assert.Equal(3 * itemVolume, chunk.TotalVolumeMm3);
            foreach (var step in chunk.Steps)
            {
                pickedOrder.Add(step.ItemId);
                Assert.Equal(result.FinalLayout.AllPlacements.Single(p => p.ItemId == step.ItemId).PalletId, step.PalletId);
            }
        }

        Assert.Equal(expectedOrder, pickedOrder.ToArray());
        Assert.Equal(
            Enumerable.Range(0, 24).ToArray(),
            plan.Chunks.SelectMany(c => c.Steps).Select(s => s.InputIndex).ToArray());
        Assert.Contains(plan.Chunks, c => c.Steps.Select(s => s.PalletId).Distinct().Count() > 1);
    }

    // TS-08 (b): empty pallets stay in the layout but are excluded from gates and aggregates.
    [Fact]
    public void TS08b_EmptyPallet_ExcludedFromGatesAndAggregates_AndTopGateHonoured()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 1000, 1000, 1000),
            TestHelpers.Pallet("p2", 300, 300, 300),
        };
        var types = new[]
        {
            TestHelpers.Type("slab", 1000, 1000, 500, WdhOnly),
            TestHelpers.Type("block", 400, 400, 200),
        };
        var items = new[] { TestHelpers.Item("i1", "slab"), TestHelpers.Item("i2", "block") };

        var openRequest = TestHelpers.Request(types, items, TestHelpers.DefaultSettings(), pallets);
        var open = new PalletizationEngine().Solve(openRequest);

        Assert.Equal(PalletizationStatus.Solved, open.Status);
        Assert.Equal(2, open.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(open, openRequest);

        var emptyLayout = Assert.Single(open.FinalLayout!.Pallets, p => p.Pallet.Id == new PalletId("p2"));
        Assert.True(emptyLayout.IsEmpty);
        var p1Layout = Assert.Single(open.FinalLayout.Pallets, p => p.Pallet.Id == new PalletId("p1"));
        Assert.Equal(2, p1Layout.ItemCount);

        var p1 = open.Evaluation.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p1"));
        var p2 = open.Evaluation.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p2"));
        Assert.True(p2.IsEmpty);
        Assert.Null(p2.FreeSpace);
        Assert.Null(p2.Perimeter);
        Assert.Null(p2.TopSurface);

        // P1: 1000 x 1000 x 700 bounding box with a 400 x 400 x 200 block on top of the slab.
        Assert.Equal(21, p1.TopSurface!.Deviation.Numerator);
        Assert.Equal(25, p1.TopSurface.Deviation.Denominator);
        Assert.Equal(200, p1.TopSurface.MaxDropMm);
        Assert.Equal(700, p1.TopSurface.TopHeightMm);
        Assert.Equal(1_000_000L, p1.TopSurface.FootprintAreaMm2);
        Assert.Equal(TestHelpers.R(133, 250), p1.Occupancy);

        var aggregate = open.Evaluation.Aggregate;
        Assert.Equal(1, aggregate.UsedPalletCount);
        Assert.Equal(TestHelpers.R(21, 25), aggregate.WorstTopDeviation);
        Assert.Equal(p1.Occupancy, aggregate.MinOccupancy);
        Assert.Equal(p1.Occupancy, aggregate.MaxOccupancy);
        Assert.Equal(Ratio.Zero, aggregate.Imbalance);

        // Top epsilon semantics: a drop equal to epsilon is not a defect, a deeper drop is.
        var epsilon199 = new PalletizationEngine().Solve(TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(topEpsilonMm: 199), pallets));
        Assert.Equal(TestHelpers.R(21, 25), epsilon199.Evaluation!.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p1")).TopSurface!.Deviation);
        Assert.Equal(200, epsilon199.Evaluation.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p1")).TopSurface!.MaxDropMm);

        var epsilon200 = new PalletizationEngine().Solve(TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(topEpsilonMm: 200), pallets));
        Assert.Equal(Ratio.Zero, epsilon200.Evaluation!.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p1")).TopSurface!.Deviation);
        Assert.Equal(200, epsilon200.Evaluation.PalletMetrics.Single(m => m.Pallet.Id == new PalletId("p1")).TopSurface!.MaxDropMm);

        // Strict gate: only used P1 violates it; the empty pallet is not a gate participant.
        var strictRequest = TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(topDeviationMax: TestHelpers.R(1, 10)), pallets);
        var strict = new PalletizationEngine().Solve(strictRequest);

        Assert.Equal(PalletizationStatus.SolvedBelowTolerance, strict.Status);
        Assert.Equal(2, strict.Evaluation!.PlacedCount);
        Assert.True(strict.Evaluation.HardConstraintsValid);
        Assert.False(strict.Evaluation.WithinToleranceGates);
        TestHelpers.AssertValid(strict, strictRequest);
        var violation = Assert.Single(strict.Evaluation.GateViolations);
        Assert.Equal(new PalletId("p1"), violation.PalletId);
        Assert.Equal(GateNames.TopDeviation, violation.Gate);
        Assert.Equal(TestHelpers.R(21, 25), violation.Actual);
        Assert.Equal(TestHelpers.R(1, 10), violation.Limit);
        Assert.Equal(1, strict.Evaluation.Aggregate.UsedPalletCount);
        Assert.Equal(TestHelpers.R(21, 25), strict.Evaluation.Aggregate.WorstTopDeviation);
        Assert.Equal(2, strict.FinalLayout!.Pallets.Count);
        Assert.True(strict.FinalLayout.Pallets.Single(p => p.Pallet.Id == new PalletId("p2")).IsEmpty);

        // Exact boundary passes.
        var boundary = new PalletizationEngine().Solve(TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(topDeviationMax: TestHelpers.R(21, 25)), pallets));
        Assert.Equal(PalletizationStatus.Solved, boundary.Status);
        Assert.True(boundary.Evaluation!.WithinToleranceGates);
        Assert.Empty(boundary.Evaluation.GateViolations);
    }

    // TS-09 (a): support threshold with and without tolerance.
    [Fact]
    public void TS09a_SupportThreshold_WithAndWithoutTolerance()
    {
        var types = new[]
        {
            TestHelpers.Type("base", 750, 1000, 200, WdhOnly),
            TestHelpers.Type("top", 1000, 1000, 200, WdhOnly),
        };
        var items = new[] { TestHelpers.Item("i1", "base"), TestHelpers.Item("i2", "top") };
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };

        // Support of the top item is 750 * 1000 / (1000 * 1000) = 3/4; effective threshold is 4/5 - 1/10 = 7/10.
        var tolerantRequest = TestHelpers.Request(
            types,
            items,
            TestHelpers.DefaultSettings(minSupportRatio: TestHelpers.R(4, 5), supportTolerance: TestHelpers.R(1, 10)),
            pallets);
        var tolerant = new PalletizationEngine(new BeamSearchOptimizer()).Solve(tolerantRequest);

        Assert.Equal(PalletizationStatus.Solved, tolerant.Status);
        Assert.Equal(2, tolerant.Evaluation!.PlacedCount);
        Assert.Empty(tolerant.Unplaced);
        TestHelpers.AssertValid(tolerant, tolerantRequest);
        var topPlacement = tolerant.FinalLayout!.AllPlacements.Single(p => p.ItemId == new ItemId("i2"));
        Assert.Equal(new Vec3(0, 0, 200), topPlacement.Origin);

        // Without tolerance the effective threshold is 4/5 and the top item cannot be placed.
        var strictRequest = TestHelpers.Request(
            types,
            items,
            TestHelpers.DefaultSettings(minSupportRatio: TestHelpers.R(4, 5)),
            pallets);
        var strict = new PalletizationEngine(new BeamSearchOptimizer()).Solve(strictRequest);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, strict.Status);
        Assert.Equal(1, strict.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(strict, strictRequest);
        var unplaced = Assert.Single(strict.Unplaced);
        Assert.Equal(new ItemId("i2"), unplaced.ItemId);
        Assert.Equal(UnplacedReasonCode.NoAdmissiblePosition, unplaced.Code);
        Assert.True(unplaced.RejectionCounts["support"] > 0);
        Assert.Equal(new[] { new ItemId("i1") }, TestHelpers.PickedItemIds(strict).ToArray());
    }

    // TS-09 (b): an overhanging base outside the pallet gives no support.
    [Fact]
    public void TS09b_OverhangBeyondPallet_IsNotSupported()
    {
        var types = new[]
        {
            TestHelpers.Type("base", 800, 1000, 200, WdhOnly),
            TestHelpers.Type("top", 1000, 1000, 200, WdhOnly),
        };
        var items = new[] { TestHelpers.Item("i1", "base"), TestHelpers.Item("i2", "top") };
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };
        var request = TestHelpers.Request(types, items, TestHelpers.DefaultSettings(), pallets);

        var result = new PalletizationEngine(new BeamSearchOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlaced, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(result, request);
        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal(new ItemId("i2"), unplaced.ItemId);
        Assert.True(unplaced.RejectionCounts["support"] > 0);

        var basePlacement = result.FinalLayout!.AllPlacements.Single();
        Assert.Equal(new Vec3(0, 0, 0), basePlacement.Origin);
    }

    // TS-09 (c): height excess is allowed only up to HeightToleranceMm.
    [Fact]
    public void TS09c_HeightTolerance_Boundary()
    {
        var types = new[] { TestHelpers.Type("a", 500, 500, 550, WdhOnly) };
        var items = new[] { TestHelpers.Item("i1", "a") };
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 500) };

        var allowedRequest = TestHelpers.Request(types, items, TestHelpers.DefaultSettings(heightToleranceMm: 50), pallets);
        var allowed = new PalletizationEngine().Solve(allowedRequest);
        Assert.Equal(PalletizationStatus.Solved, allowed.Status);
        Assert.Equal(1, allowed.Evaluation!.PlacedCount);
        Assert.Empty(allowed.Unplaced);
        TestHelpers.AssertValid(allowed, allowedRequest);
        Assert.Equal(new Vec3(0, 0, 0), allowed.FinalLayout!.AllPlacements.Single().Origin);

        var rejectedRequest = TestHelpers.Request(types, items, TestHelpers.DefaultSettings(heightToleranceMm: 49), pallets);
        var rejected = new PalletizationEngine().Solve(rejectedRequest);
        Assert.Equal(PalletizationStatus.PartiallyPlaced, rejected.Status);
        Assert.Equal(0, rejected.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(rejected, rejectedRequest);
        var unplaced = Assert.Single(rejected.Unplaced);
        Assert.Equal(new ItemId("i1"), unplaced.ItemId);
        Assert.True(unplaced.RejectionCounts["height"] > 0);
        Assert.True(rejected.FinalLayout!.Pallets.Single().IsEmpty);
        Assert.Empty(rejected.PickingPlan!.Chunks);
        Assert.Equal(0, rejected.Evaluation.Aggregate.UsedPalletCount);
        Assert.Null(rejected.Evaluation.Aggregate.WorstPerimeter);
        Assert.Null(rejected.Evaluation.Aggregate.WorstTopDeviation);
        Assert.Null(rejected.Evaluation.Aggregate.WorstFreeSpace);
        Assert.Null(rejected.Evaluation.Aggregate.Imbalance);
    }

    // TS-09 (d): horizontal overhang tolerance, perimeter by absolute value and the perimeter gate.
    [Fact]
    public void TS09d_OverhangTolerance_PerimeterByAbsoluteValue_AndGate()
    {
        var types = new[] { TestHelpers.Type("a", 1100, 1000, 100, WdhOnly) };
        var items = new[] { TestHelpers.Item("i1", "a") };
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };
        var support = TestHelpers.R(9, 10);

        // Width 1100 over a 1000 pallet can only fit with 50 mm overhang on each X side.
        var openRequest = TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(overhangToleranceMm: 50, minSupportRatio: support), pallets);
        var open = new PalletizationEngine().Solve(openRequest);

        Assert.Equal(PalletizationStatus.Solved, open.Status);
        Assert.Equal(1, open.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(open, openRequest);
        var placement = open.FinalLayout!.AllPlacements.Single();
        Assert.Equal(new Vec3(-50, 0, 0), placement.Origin);

        var metrics = Assert.Single(open.Evaluation.PalletMetrics);
        var perimeter = metrics.Perimeter!;
        Assert.Equal(TestHelpers.R(1, 20), perimeter.NegativeX);
        Assert.Equal(TestHelpers.R(1, 20), perimeter.PositiveX);
        Assert.Equal(Ratio.Zero, perimeter.NegativeY);
        Assert.Equal(Ratio.Zero, perimeter.PositiveY);
        Assert.Equal(TestHelpers.R(1, 20), perimeter.Worst);
        Assert.Equal(TestHelpers.R(1, 20), open.Evaluation.Aggregate.WorstPerimeter);

        // Gate 1/100 is violated by 1/20 -> below tolerance, full report still returned.
        var strictRequest = TestHelpers.Request(
            types,
            items,
            TestHelpers.DefaultSettings(overhangToleranceMm: 50, minSupportRatio: support, perimeterMax: TestHelpers.R(1, 100)),
            pallets);
        var strict = new PalletizationEngine().Solve(strictRequest);
        Assert.Equal(PalletizationStatus.SolvedBelowTolerance, strict.Status);
        Assert.Equal(1, strict.Evaluation!.PlacedCount);
        Assert.True(strict.Evaluation.HardConstraintsValid);
        Assert.False(strict.Evaluation.WithinToleranceGates);
        TestHelpers.AssertValid(strict, strictRequest);
        var violation = Assert.Single(strict.Evaluation.GateViolations);
        Assert.Equal(new PalletId("p"), violation.PalletId);
        Assert.Equal(GateNames.Perimeter, violation.Gate);
        Assert.Equal(TestHelpers.R(1, 20), violation.Actual);
        Assert.Equal(TestHelpers.R(1, 100), violation.Limit);
        Assert.Equal(new Vec3(-50, 0, 0), strict.FinalLayout!.AllPlacements.Single().Origin);

        // Gate 1/20 is met exactly -> Solved.
        var boundary = new PalletizationEngine().Solve(TestHelpers.Request(
            types,
            items,
            TestHelpers.DefaultSettings(overhangToleranceMm: 50, minSupportRatio: support, perimeterMax: TestHelpers.R(1, 20)),
            pallets));
        Assert.Equal(PalletizationStatus.Solved, boundary.Status);
        Assert.True(boundary.Evaluation!.WithinToleranceGates);
        Assert.Empty(boundary.Evaluation.GateViolations);

        // Tolerance 49 rejects the item on horizontal bounds.
        var tooSmallRequest = TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(overhangToleranceMm: 49, minSupportRatio: support), pallets);
        var tooSmall = new PalletizationEngine().Solve(tooSmallRequest);
        Assert.Equal(PalletizationStatus.PartiallyPlaced, tooSmall.Status);
        Assert.Equal(0, tooSmall.Evaluation!.PlacedCount);
        TestHelpers.AssertValid(tooSmall, tooSmallRequest);
        var unplaced = Assert.Single(tooSmall.Unplaced);
        Assert.Equal(new ItemId("i1"), unplaced.ItemId);
        Assert.True(unplaced.RejectionCounts["bounds"] > 0);
        Assert.Empty(tooSmall.PickingPlan!.Chunks);
    }

    // TS-09 (e): partial placement with a failed gate -> PartiallyPlacedBelowTolerance.
    [Fact]
    public void TS09e_PartialPlacementBelowTolerance()
    {
        var types = new[]
        {
            TestHelpers.Type("tall", 500, 1000, 1000, WdhOnly),
            TestHelpers.Type("wide", 600, 1000, 100, WdhOnly),
        };
        var items = new[] { TestHelpers.Item("i1", "tall"), TestHelpers.Item("i2", "wide") };
        var pallets = new[] { TestHelpers.Pallet("p", 1000, 1000, 1000) };
        var request = TestHelpers.Request(
            types, items, TestHelpers.DefaultSettings(perimeterMax: Ratio.Zero), pallets);

        var result = new PalletizationEngine(new BeamSearchOptimizer()).Solve(request);

        Assert.Equal(PalletizationStatus.PartiallyPlacedBelowTolerance, result.Status);
        Assert.Equal(1, result.Evaluation!.PlacedCount);
        Assert.Equal(2, result.Evaluation.TotalItemCount);
        Assert.True(result.Evaluation.HardConstraintsValid);
        Assert.False(result.Evaluation.WithinToleranceGates);
        TestHelpers.AssertValid(result, request);

        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal(new ItemId("i2"), unplaced.ItemId);
        Assert.True(unplaced.RejectionCounts["bounds"] > 0);
        Assert.True(unplaced.RejectionCounts["height"] > 0);
        Assert.True(unplaced.RejectionCounts["overlap"] > 0);

        var violation = Assert.Single(result.Evaluation.GateViolations);
        Assert.Equal(new PalletId("p"), violation.PalletId);
        Assert.Equal(GateNames.Perimeter, violation.Gate);
        Assert.Equal(TestHelpers.R(1, 2), violation.Actual);
        Assert.Equal(Ratio.Zero, violation.Limit);
        Assert.Equal(new[] { new ItemId("i1") }, TestHelpers.PickedItemIds(result).ToArray());
    }
}
