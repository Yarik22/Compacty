namespace Compacty.Palletization.Tests;

public class PickingTests
{
    private static PalletizationProblem MakeProblem(
        PalletSpec[] pallets,
        long chunkVolume,
        params (string Id, int Width, int Depth, int Height)[] items)
    {
        var types = new List<ItemType>();
        var instances = new List<Item>();
        foreach (var (id, width, depth, height) in items)
        {
            types.Add(TestHelpers.Type("type-" + id, width, depth, height));
            instances.Add(TestHelpers.Item(id, "type-" + id));
        }

        return TestHelpers.Problem(pallets, types, instances, TestHelpers.DefaultSettings(maxChunkVolume: chunkVolume));
    }

    [Fact]
    public void Chunks_AccumulateByVolume_AndSkipUnplaced()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { pallet },
            9000,
            ("i1", 30, 10, 10),
            ("i2", 40, 10, 10),
            ("i3", 20, 10, 10),
            ("i4", 50, 10, 10));
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(pallet, new[]
                {
                    TestHelpers.Place("i1", "p", 0, 0, 0),
                    TestHelpers.Place("i3", "p", 100, 0, 0),
                    TestHelpers.Place("i4", "p", 200, 0, 0),
                }),
            },
            new[] { new ItemId("i2") });

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Equal(2, plan.Chunks.Count);
        Assert.Equal(3, plan.ItemCount);

        Assert.Equal(1, plan.Chunks[0].Number);
        Assert.Equal(5000, plan.Chunks[0].TotalVolumeMm3);
        Assert.Equal(new[] { "i1", "i3" }, plan.Chunks[0].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(new[] { 0, 2 }, plan.Chunks[0].Steps.Select(s => s.InputIndex).ToArray());

        Assert.Equal(2, plan.Chunks[1].Number);
        Assert.Equal(5000, plan.Chunks[1].TotalVolumeMm3);
        Assert.Equal(new[] { "i4" }, plan.Chunks[1].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(3, plan.Chunks[1].Steps[0].InputIndex);
    }

    [Fact]
    public void OversizedItem_FormsSingleChunk()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { pallet },
            10000,
            ("i1", 50, 10, 10),
            ("i2", 120, 10, 10),
            ("i3", 50, 10, 10));
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(pallet, new[]
                {
                    TestHelpers.Place("i1", "p", 0, 0, 0),
                    TestHelpers.Place("i2", "p", 0, 100, 0),
                    TestHelpers.Place("i3", "p", 0, 200, 0),
                }),
            },
            Array.Empty<ItemId>());

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Equal(3, plan.Chunks.Count);
        Assert.Equal(new[] { "i1" }, plan.Chunks[0].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(5000, plan.Chunks[0].TotalVolumeMm3);
        Assert.Equal(new[] { "i2" }, plan.Chunks[1].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(12000, plan.Chunks[1].TotalVolumeMm3);
        Assert.Equal(new[] { "i3" }, plan.Chunks[2].Steps.Select(s => s.ItemId.Value).ToArray());
    }

    [Fact]
    public void ExactLimit_ClosesChunk()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { pallet },
            10000,
            ("i1", 60, 10, 10),
            ("i2", 40, 10, 10),
            ("i3", 30, 10, 10));
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(pallet, new[]
                {
                    TestHelpers.Place("i1", "p", 0, 0, 0),
                    TestHelpers.Place("i2", "p", 100, 0, 0),
                    TestHelpers.Place("i3", "p", 200, 0, 0),
                }),
            },
            Array.Empty<ItemId>());

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Equal(2, plan.Chunks.Count);
        Assert.Equal(10000, plan.Chunks[0].TotalVolumeMm3);
        Assert.Equal(2, plan.Chunks[0].Steps.Count);
        Assert.Equal(3000, plan.Chunks[1].TotalVolumeMm3);
    }

    [Fact]
    public void MultiplePallets_ShareOneStream_AndNotesFollowItem()
    {
        var p1 = TestHelpers.Pallet("p1", 1000, 1000, 1000);
        var p2 = TestHelpers.Pallet("p2", 1000, 1000, 1000);
        var problem = MakeProblem(
            new[] { p1, p2 },
            2_000_000,
            ("i1", 100, 100, 100),
            ("i2", 100, 100, 100),
            ("i3", 100, 100, 100),
            ("i4", 100, 100, 100));

        var placement1 = TestHelpers.Place("i1", "p1", 0, 0, 0);
        var placement2 = TestHelpers.Place("i2", "p2", 0, 0, 0);
        var placement3 = TestHelpers.Place("i3", "p1", 0, 0, 100);
        var note1 = new InformationalNote(NoteKind.Pad, "pad i1", new ItemId("i1"), new PalletId("p1"), "pad-note");
        var note3 = new InformationalNote(NoteKind.Pad, "pad i3", new ItemId("i3"), new PalletId("p1"), "pad-note");
        var note4 = new InformationalNote(NoteKind.Pad, "pad i4", new ItemId("i4"), null, "pad-note");
        var general = new InformationalNote(NoteKind.General, "general", null, null, "general");
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(p1, new[] { placement1, placement3 }),
                new PalletLayout(p2, new[] { placement2 }),
            },
            new[] { new ItemId("i4") },
            new[] { note1, general, note3, note4 });

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Equal(2, plan.Chunks.Count);
        Assert.Equal(4, plan.Notes.Count);
        Assert.Equal(new[] { "i1", "i2" }, plan.Chunks[0].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(new[] { "p1", "p2" }, plan.Chunks[0].Steps.Select(s => s.PalletId.Value).ToArray());
        Assert.Equal(2_000_000, plan.Chunks[0].TotalVolumeMm3);
        Assert.Equal(new[] { "i3" }, plan.Chunks[1].Steps.Select(s => s.ItemId.Value).ToArray());

        Assert.Equal(placement1, plan.Chunks[0].Steps[0].Placement);
        Assert.Equal(placement2, plan.Chunks[0].Steps[1].Placement);
        Assert.Equal(placement3, plan.Chunks[1].Steps[0].Placement);
        Assert.Equal(new[] { note1 }, plan.Chunks[0].Steps[0].Notes);
        Assert.Empty(plan.Chunks[0].Steps[1].Notes);
        Assert.Equal(new[] { note3 }, plan.Chunks[1].Steps[0].Notes);

        var pickedIds = plan.Chunks.SelectMany(c => c.Steps).Select(s => s.ItemId).ToList();
        Assert.Equal(3, pickedIds.Count);
        Assert.Equal(3, pickedIds.Distinct().Count());
        Assert.DoesNotContain(new ItemId("i4"), pickedIds);
    }

    [Fact]
    public void ConsecutiveDuplicateType_KeepsWholeGroupInOneChunk()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var types = new[]
        {
            TestHelpers.Type("type-x", 30, 10, 10),
            TestHelpers.Type("type-d", 40, 10, 10),
            TestHelpers.Type("type-y", 20, 10, 10),
        };
        var items = new[]
        {
            TestHelpers.Item("x1", "type-x"),
            TestHelpers.Item("d1", "type-d"),
            TestHelpers.Item("d2", "type-d"),
            TestHelpers.Item("y1", "type-y"),
        };
        var problem = TestHelpers.Problem(
            new[] { pallet },
            types,
            items,
            TestHelpers.DefaultSettings(maxChunkVolume: 10_000));
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(pallet, new[]
                {
                    TestHelpers.Place("x1", "p", 0, 0, 0),
                    TestHelpers.Place("d1", "p", 100, 0, 0),
                    TestHelpers.Place("d2", "p", 200, 0, 0),
                    TestHelpers.Place("y1", "p", 300, 0, 0),
                }),
            },
            Array.Empty<ItemId>());

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Equal(2, plan.Chunks.Count);
        Assert.Equal(new[] { "x1" }, plan.Chunks[0].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(3000, plan.Chunks[0].TotalVolumeMm3);
        Assert.Equal(new[] { "d1", "d2", "y1" }, plan.Chunks[1].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(10_000, plan.Chunks[1].TotalVolumeMm3);
    }

    [Fact]
    public void DuplicateTypeGroupLargerThanChunk_SplitsByVolume()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var types = new[] { TestHelpers.Type("type-d", 40, 10, 10) };
        var items = new[]
        {
            TestHelpers.Item("d1", "type-d"),
            TestHelpers.Item("d2", "type-d"),
            TestHelpers.Item("d3", "type-d"),
        };
        var problem = TestHelpers.Problem(
            new[] { pallet },
            types,
            items,
            TestHelpers.DefaultSettings(maxChunkVolume: 10_000));
        var layout = new FinalLayout(
            new[]
            {
                new PalletLayout(pallet, new[]
                {
                    TestHelpers.Place("d1", "p", 0, 0, 0),
                    TestHelpers.Place("d2", "p", 100, 0, 0),
                    TestHelpers.Place("d3", "p", 200, 0, 0),
                }),
            },
            Array.Empty<ItemId>());

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Equal(2, plan.Chunks.Count);
        Assert.Equal(new[] { "d1", "d2" }, plan.Chunks[0].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(8000, plan.Chunks[0].TotalVolumeMm3);
        Assert.Equal(new[] { "d3" }, plan.Chunks[1].Steps.Select(s => s.ItemId.Value).ToArray());
        Assert.Equal(4000, plan.Chunks[1].TotalVolumeMm3);
    }

    [Fact]
    public void AllUnplaced_ProducesEmptyPlan()
    {
        var pallet = TestHelpers.Pallet("p", 1000, 1000, 1000);
        var problem = MakeProblem(new[] { pallet }, 10000, ("i1", 10, 10, 10), ("i2", 10, 10, 10));
        var layout = new FinalLayout(
            new[] { new PalletLayout(pallet, Array.Empty<Placement>()) },
            new[] { new ItemId("i1"), new ItemId("i2") });

        var plan = new PickingPlanner().Build(layout, problem);

        Assert.Empty(plan.Chunks);
        Assert.Empty(plan.Notes);
        Assert.Equal(0, plan.ItemCount);
    }
}
