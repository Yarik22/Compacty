using System.Text.Json;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Host;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Tests.Host;

public sealed class HostContractTests
{
    [Fact]
    public void Solve_EightBoxes_SolvedAndSingleChunk()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1200}],
          "itemTypes":[{"id":"box","size":{"width":300,"depth":200,"height":200}}],
          "items":[
            {"id":"i1","typeId":"box"},{"id":"i2","typeId":"box"},
            {"id":"i3","typeId":"box"},{"id":"i4","typeId":"box"},
            {"id":"i5","typeId":"box"},{"id":"i6","typeId":"box"},
            {"id":"i7","typeId":"box"},{"id":"i8","typeId":"box"}
          ],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("Solved", root.GetProperty("status").GetString());
        Assert.Equal(8, root.GetProperty("evaluation").GetProperty("placedCount").GetInt32());
        Assert.Equal(8, root.GetProperty("evaluation").GetProperty("totalItemCount").GetInt32());
        Assert.Single(root.GetProperty("pickingPlan").GetProperty("chunks").EnumerateArray());
        var placements = root.GetProperty("finalLayout").GetProperty("pallets")[0].GetProperty("placements");
        Assert.Equal(8, placements.GetArrayLength());
        Assert.Equal("box", placements[0].GetProperty("typeId").GetString());
        Assert.Equal(300, placements[0].GetProperty("size").GetProperty("width").GetInt32());
    }

    [Fact]
    public void Solve_PadTags_NotesInLayoutAndPicking()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1200}],
          "itemTypes":[{"id":"t","size":{"width":300,"depth":200,"height":200},"tags":["needs-pad"]}],
          "items":[{"id":"i1","typeId":"t"},{"id":"i2","typeId":"t"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.Equal("Solved", root.GetProperty("status").GetString());
        var notes = root.GetProperty("finalLayout").GetProperty("notes");
        Assert.Equal(2, notes.GetArrayLength());
        Assert.Equal("Pad", notes[0].GetProperty("kind").GetString());
        Assert.Equal("i1", notes[0].GetProperty("relatedItemId").GetString());
        var planNotes = root.GetProperty("pickingPlan").GetProperty("notes");
        Assert.Equal(2, planNotes.GetArrayLength());
    }

    [Fact]
    public void Solve_UnplacedItem_ReportsRejectionCountsAndNoNotes()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":100,"depth":100,"maxHeight":100}],
          "itemTypes":[{"id":"big","size":{"width":200,"depth":200,"height":200},"tags":["needs-pad"]}],
          "items":[{"id":"i1","typeId":"big"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.Equal("PartiallyPlaced", root.GetProperty("status").GetString());
        var unplaced = root.GetProperty("unplaced");
        Assert.Single(unplaced.EnumerateArray());
        var u = unplaced[0];
        Assert.Equal("i1", u.GetProperty("itemId").GetString());
        Assert.True(u.GetProperty("rejectionCounts").GetProperty("bounds").GetInt32() > 0);
        Assert.Empty(root.GetProperty("finalLayout").GetProperty("notes").EnumerateArray());
    }

    [Fact]
    public void Solve_InvalidJson_ReturnsProtocolError()
    {
        using var doc = JsonDocument.Parse(HostContract.SolveToJson("{ nope"));
        var root = doc.RootElement;
        Assert.False(root.GetProperty("ok").GetBoolean());
        Assert.Equal("InvalidJson", root.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("status").ValueKind);
    }

    [Fact]
    public void Solve_EmptyPallets_ReturnsInvalidInput()
    {
        var json = """
        {"pallets":[],"itemTypes":[],"items":[],"settings":{
          "support":{"minSupportRatio":"1","supportTolerance":"0"},
          "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
          "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
          "chunk":{"maxChunkVolumeMm3":1}}}
        """;
        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("InvalidInput", root.GetProperty("status").GetString());
        Assert.Contains(root.GetProperty("inputErrors").EnumerateArray(), e => e.GetProperty("code").GetString() == "EmptyPallets");
    }

    [Fact]
    public void Solve_MissingSettings_ReturnsMissingSettings()
    {
        var json = """{"pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1000}],"itemTypes":[],"items":[]}""";
        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("InvalidInput", root.GetProperty("status").GetString());
        Assert.Contains(root.GetProperty("inputErrors").EnumerateArray(), e => e.GetProperty("code").GetString() == "MissingSettings");
    }

    [Fact]
    public void Solve_RatioFormats_And_GateViolation()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1200}],
          "itemTypes":[{"id":"box","size":{"width":200,"depth":200,"height":200}}],
          "items":[{"id":"i1","typeId":"box"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0.1"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":"1/4","topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;
        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("SolvedBelowTolerance", root.GetProperty("status").GetString());
        var gv = root.GetProperty("evaluation").GetProperty("gateViolations");
        Assert.Single(gv.EnumerateArray());
        Assert.Equal("1/4", gv[0].GetProperty("limit").GetString());
    }

    [Fact]
    public void Solve_MultiPallet_EmptyPalletPresentAndUsedCountOne()
    {
        var json = """
        {
          "pallets":[
            {"id":"p1","width":100,"depth":100,"maxHeight":100},
            {"id":"p2","width":1200,"depth":800,"maxHeight":1200}
          ],
          "itemTypes":[{"id":"box","size":{"width":200,"depth":200,"height":200}}],
          "items":[{"id":"i1","typeId":"box"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;
        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.Equal("Solved", root.GetProperty("status").GetString());
        var pallets = root.GetProperty("finalLayout").GetProperty("pallets");
        Assert.Equal(2, pallets.GetArrayLength());
        Assert.Equal(1, root.GetProperty("evaluation").GetProperty("aggregate").GetProperty("usedPalletCount").GetInt32());
    }

    [Fact]
    public void Solve_EmptyAllowedOrientations_ProtocolError()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1200}],
          "itemTypes":[{"id":"box","size":{"width":200,"depth":200,"height":200},"allowedOrientations":[]}],
          "items":[{"id":"i1","typeId":"box"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;
        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.False(root.GetProperty("ok").GetBoolean());
        Assert.Equal("InvalidRequest", root.GetProperty("error").GetProperty("code").GetString());
        Assert.Contains("allowedOrientations", root.GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public void SerializeRequest_RoundTripsThroughBuildRequest()
    {
        var request = new PalletizationRequest(
            new List<ItemType>
            {
                new ItemType(new ItemTypeId("standard"), new Size3(600, 400, 500), OrientationSet.All),
                new ItemType(new ItemTypeId("upright"), new Size3(500, 300, 400), OrientationSet.From(Orientation.WDH, Orientation.DWH), new[] { "needs-pad" }),
            },
            new List<Item>
            {
                new Item(new ItemId("i1"), new ItemTypeId("standard")),
                new Item(new ItemId("i2"), new ItemTypeId("upright"), OrientationSet.From(Orientation.WDH), new[] { "fragile" }),
            },
            new PalletizationSettings(
                new SupportSettings(Ratio.Create(4, 5), Ratio.Create(1, 20)),
                new BoundarySettings(10, 20),
                new ToleranceGates(Ratio.Create(1, 3), Ratio.Create(1, 4), 50),
                new ChunkSettings(200_000_000)),
            new List<PalletSpec> { new PalletSpec(new PalletId("p1"), 1200, 800, 1800) });

        var roundTripped = HostContract.BuildRequest(HostContract.SerializeRequest(request));

        Assert.NotNull(roundTripped.Pallets);
        Assert.Single(roundTripped.Pallets);
        Assert.Equal("p1", roundTripped.Pallets[0].Id.Value);
        Assert.Equal(1200, roundTripped.Pallets[0].Width);

        Assert.NotNull(roundTripped.ItemTypes);
        Assert.Equal(2, roundTripped.ItemTypes.Count);
        Assert.Equal(OrientationSet.From(Orientation.WDH, Orientation.DWH), roundTripped.ItemTypes[1].AllowedOrientations);
        Assert.Contains("needs-pad", roundTripped.ItemTypes[1].Tags);

        Assert.NotNull(roundTripped.Items);
        Assert.Equal(2, roundTripped.Items.Count);
        Assert.Equal(OrientationSet.From(Orientation.WDH), roundTripped.Items[1].AllowedOrientationsOverride);
        Assert.Contains("fragile", roundTripped.Items[1].ExtraTags);

        var settings = roundTripped.Settings!;
        Assert.Equal(Ratio.Create(4, 5), settings.Support.MinSupportRatio);
        Assert.Equal(Ratio.Create(1, 20), settings.Support.SupportTolerance);
        Assert.Equal(10, settings.Boundaries.OverhangToleranceMm);
        Assert.Equal(20, settings.Boundaries.HeightToleranceMm);
        Assert.Equal(Ratio.Create(1, 3), settings.Gates.PerimeterMax);
        Assert.Equal(Ratio.Create(1, 4), settings.Gates.TopDeviationMax);
        Assert.Equal(50, settings.Gates.TopEpsilonMm);
        Assert.Equal(200_000_000L, settings.Chunk.MaxChunkVolumeMm3);
    }

    [Fact]
    public void Solve_FoodTag_BlocksStackingOnTaggedItem()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":100,"depth":100,"maxHeight":100}],
          "itemTypes":[
            {"id":"food","size":{"width":100,"depth":100,"height":20},"allowedOrientations":["WDH"],"tags":["food"]},
            {"id":"box","size":{"width":50,"depth":50,"height":20},"allowedOrientations":["WDH"]}
          ],
          "items":[{"id":"food-1","typeId":"food"},{"id":"box-1","typeId":"box"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("PartiallyPlaced", root.GetProperty("status").GetString());
        Assert.Equal(1, root.GetProperty("evaluation").GetProperty("placedCount").GetInt32());
        var unplaced = Assert.Single(root.GetProperty("unplaced").EnumerateArray());
        Assert.Equal("box-1", unplaced.GetProperty("itemId").GetString());
        Assert.True(unplaced.GetProperty("rejectionCounts").GetProperty("rule").GetInt32() > 0);
        Assert.Empty(root.GetProperty("evaluation").GetProperty("violations").EnumerateArray());
    }

    [Fact]
    public void Solve_WaterTag_BlocksWaterOnWater()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":100,"depth":100,"maxHeight":100}],
          "itemTypes":[
            {"id":"water","size":{"width":100,"depth":100,"height":20},"allowedOrientations":["WDH"],"tags":["water"]}
          ],
          "items":[{"id":"water-1","typeId":"water"},{"id":"water-2","typeId":"water"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("PartiallyPlaced", root.GetProperty("status").GetString());
        Assert.Equal(1, root.GetProperty("evaluation").GetProperty("placedCount").GetInt32());
        var unplaced = Assert.Single(root.GetProperty("unplaced").EnumerateArray());
        Assert.Equal("water-2", unplaced.GetProperty("itemId").GetString());
        Assert.True(unplaced.GetProperty("rejectionCounts").GetProperty("rule").GetInt32() > 0);
        Assert.Empty(root.GetProperty("evaluation").GetProperty("violations").EnumerateArray());
    }

    [Fact]
    public void Solve_FragileTag_RejectsNonUprightOrientation()
    {
        var json = """
        {
          "pallets":[{"id":"p1","width":500,"depth":400,"maxHeight":1000}],
          "itemTypes":[
            {"id":"fragile","size":{"width":600,"depth":400,"height":300},"allowedOrientations":["DHW"],"tags":["fragile"]}
          ],
          "items":[{"id":"fragile-1","typeId":"fragile"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("PartiallyPlaced", root.GetProperty("status").GetString());
        Assert.Equal(0, root.GetProperty("evaluation").GetProperty("placedCount").GetInt32());
        var unplaced = Assert.Single(root.GetProperty("unplaced").EnumerateArray());
        Assert.Equal("fragile-1", unplaced.GetProperty("itemId").GetString());
        Assert.True(unplaced.GetProperty("rejectionCounts").GetProperty("rule").GetInt32() > 0);
        Assert.Empty(root.GetProperty("evaluation").GetProperty("violations").EnumerateArray());
    }

    [Theory]
    [InlineData("surface-aware", "surface-aware", null)]
    [InlineData("surface", "surface-aware", null)]
    [InlineData("beam", "beam-search", 4)]
    [InlineData("beam:8", "beam-search", 8)]
    [InlineData("beam-search:2", "beam-search", 2)]
    [InlineData("greedy", "greedy-extreme-points", null)]
    [InlineData("layer", "layer-based", null)]
    public void TryCreateOptimizer_ParsesSupportedSpecs(string spec, string expectedId, int? expectedWidth)
    {
        Assert.True(HostContract.TryCreateOptimizer(spec, out var optimizer, out var error));
        Assert.Equal(string.Empty, error);
        Assert.NotNull(optimizer);
        Assert.Equal(expectedId, optimizer!.Id);
        if (expectedWidth is null)
        {
            Assert.Null(optimizer as BeamSearchOptimizer);
        }
        else
        {
            Assert.Equal(expectedWidth.Value, Assert.IsType<BeamSearchOptimizer>(optimizer).BeamWidth);
        }
    }

    [Theory]
    [InlineData("beam:0")]
    [InlineData("beam:-1")]
    [InlineData("beam:x")]
    [InlineData("greedy:2")]
    [InlineData("surface-aware:2")]
    [InlineData("unknown")]
    public void TryCreateOptimizer_RejectsInvalidSpecs(string spec)
    {
        Assert.False(HostContract.TryCreateOptimizer(spec, out var optimizer, out var error));
        Assert.Null(optimizer);
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void SolveToJson_ReportsAndUsesSelectedOptimizer()
    {
        var pallets = new[]
        {
            TestHelpers.Pallet("p1", 120, 100, 120),
            TestHelpers.Pallet("p2", 100, 100, 100),
        };
        var types = new[]
        {
            TestHelpers.Type("t1", 40, 30, 25),
            TestHelpers.Type("t2", 35, 35, 40),
            TestHelpers.Type("t3", 50, 20, 30),
            TestHelpers.Type("t4", 25, 25, 25),
        };
        var items = Enumerable.Range(0, 18)
            .Select(i => TestHelpers.Item($"i{i + 1}", types[i % types.Length].Id.Value))
            .ToArray();
        var request = TestHelpers.Request(
            types,
            items,
            settings: TestHelpers.DefaultSettings(
                minSupportRatio: TestHelpers.R(4, 5),
                supportTolerance: TestHelpers.R(1, 20)),
            pallets: pallets);
        var json = HostContract.SerializeRequest(request);
        var distinctKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var spec in new[] { "greedy", "beam:2", "beam:4", "layer" })
        {
            Assert.True(HostContract.TryCreateOptimizer(spec, out var optimizer, out _));
            Assert.NotNull(optimizer);

            using var doc = JsonDocument.Parse(HostContract.SolveToJson(json, optimizer: optimizer));
            var root = doc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());

            var metadata = root.GetProperty("optimizer");
            Assert.Equal(optimizer!.Id, metadata.GetProperty("id").GetString());
            if (optimizer is BeamSearchOptimizer beam)
            {
                Assert.Equal(beam.BeamWidth, metadata.GetProperty("beamWidth").GetInt32());
            }
            else
            {
                Assert.Equal(JsonValueKind.Null, metadata.GetProperty("beamWidth").ValueKind);
            }

            var expected = new PalletizationEngine(optimizer).Solve(HostContract.BuildRequest(json));
            var tieBreakKey = root.GetProperty("evaluation").GetProperty("tieBreakKey").GetString();
            Assert.Equal(expected.Evaluation!.TieBreakKey, tieBreakKey);
            distinctKeys.Add(tieBreakKey!);
        }

        Assert.True(distinctKeys.Count > 1, "Selected optimizers should produce different layouts for this request.");
    }

    [Fact]
    public void SolveToJson_WithoutOptimizer_UsesSurfaceAwareByDefault()
    {
        var request = TestHelpers.Request(
            new[] { TestHelpers.Type("box", 400, 300, 200) },
            TestHelpers.ItemsOfType("box", 4),
            pallets: new[] { TestHelpers.Pallet("p1", 1200, 800, 1800) });
        var json = HostContract.SerializeRequest(request);

        using var doc = JsonDocument.Parse(HostContract.SolveToJson(json));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("Solved", root.GetProperty("status").GetString());
        var metadata = root.GetProperty("optimizer");
        Assert.Equal(SurfaceAwareOptimizer.OptimizerId, metadata.GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, metadata.GetProperty("beamWidth").ValueKind);

        var expected = new PalletizationEngine(new SurfaceAwareOptimizer()).Solve(request);
        Assert.Equal(
            expected.Evaluation!.TieBreakKey,
            root.GetProperty("evaluation").GetProperty("tieBreakKey").GetString());
    }

    [Fact]
    public void EvaluateLayoutToJson_ValidManualPlacement_EvaluatesWithoutOptimizer()
    {
        var request = TestHelpers.Request(
            new[] { TestHelpers.Type("box", 50, 50, 20, Orientation.WDH) },
            new[] { TestHelpers.Item("i1", "box"), TestHelpers.Item("i2", "box") },
            pallets: new[] { TestHelpers.Pallet("p1", 100, 100, 100) });
        var requestJson = HostContract.SerializeRequest(request);
        var layoutJson = """
        {
          "placements":[
            {"itemId":"i1","palletId":"p1","orientation":"WDH","origin":{"x":0,"y":0,"z":0}}
          ],
          "unplaced":["i2"]
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.EvaluateLayoutToJson(requestJson, layoutJson));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("PartiallyPlaced", root.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("optimizer").ValueKind);
        Assert.Equal(1, root.GetProperty("evaluation").GetProperty("placedCount").GetInt32());
        Assert.True(root.GetProperty("evaluation").GetProperty("hardConstraintsValid").GetBoolean());
        Assert.Empty(root.GetProperty("evaluation").GetProperty("violations").EnumerateArray());
        Assert.Single(root.GetProperty("finalLayout").GetProperty("pallets")[0].GetProperty("placements").EnumerateArray());
        var unplaced = Assert.Single(root.GetProperty("unplaced").EnumerateArray());
        Assert.Equal("i2", unplaced.GetProperty("itemId").GetString());
    }

    [Fact]
    public void EvaluateLayoutToJson_InvalidManualPlacement_ReportsViolations()
    {
        var request = TestHelpers.Request(
            new[] { TestHelpers.Type("box", 50, 50, 20, Orientation.WDH) },
            new[] { TestHelpers.Item("i1", "box") },
            pallets: new[] { TestHelpers.Pallet("p1", 100, 100, 100) });
        var requestJson = HostContract.SerializeRequest(request);
        var layoutJson = """
        {
          "placements":[
            {"itemId":"i1","palletId":"p1","orientation":"WDH","origin":{"x":80,"y":0,"z":0}}
          ],
          "unplaced":[]
        }
        """;

        using var doc = JsonDocument.Parse(HostContract.EvaluateLayoutToJson(requestJson, layoutJson));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.False(root.GetProperty("evaluation").GetProperty("hardConstraintsValid").GetBoolean());
        Assert.Contains(
            root.GetProperty("evaluation").GetProperty("violations").EnumerateArray(),
            v => v.GetProperty("code").GetString() == "HorizontalBoundsExceeded");
    }

    [Fact]
    public void HostCli_ParsesOptimizerAndPositionals()
    {
        Assert.True(HostCli.TryParse(
            new[] { "request.json", "response.json", "--pretty", "--optimizer", "beam:8" },
            out var options,
            out var error));
        Assert.Equal(string.Empty, error);
        Assert.True(options.Pretty);
        Assert.False(options.Stdio);
        Assert.Equal("beam:8", options.OptimizerSpec);
        Assert.Null(options.LayoutSpec);
        Assert.Equal(new[] { "request.json", "response.json" }, options.Positionals);

        Assert.True(HostCli.TryParse(new[] { "--stdio", "--optimizer=layer" }, out var stdio, out _));
        Assert.True(stdio.Stdio);
        Assert.Equal("layer", stdio.OptimizerSpec);
        Assert.Empty(stdio.Positionals);

        Assert.True(HostCli.TryParse(
            new[] { "request.json", "response.json", "--layout", "layout.json" },
            out var layout,
            out _));
        Assert.Equal("layout.json", layout.LayoutSpec);
        Assert.Equal(new[] { "request.json", "response.json" }, layout.Positionals);

        Assert.True(HostCli.TryParse(
            new[] { "request.json", "response.json", "--generator=ems" },
            out var ems,
            out _));
        Assert.Equal("ems", ems.GeneratorSpec);
    }

    [Fact]
    public void TryCreateOptimizer_SupportsCandidateGenerators()
    {
        Assert.True(HostContract.TryCreateCandidateGenerator("ems", out var ems, out var error));
        Assert.Equal(string.Empty, error);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(ems);

        Assert.True(HostContract.TryCreateCandidateGenerator(null, out var defaultGenerator, out error));
        Assert.Equal(string.Empty, error);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(defaultGenerator);

        Assert.True(HostContract.TryCreateCandidateGenerator("ep", out var ep, out error));
        Assert.Equal(string.Empty, error);
        Assert.IsType<ExtremePointCandidateGenerator>(ep);

        Assert.False(HostContract.TryCreateCandidateGenerator("unknown", out _, out error));
        Assert.NotEqual(string.Empty, error);

        Assert.True(HostContract.TryCreateOptimizer(null, out var defaultOptimizer, out error));
        Assert.Equal(string.Empty, error);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(
            Assert.IsType<SurfaceAwareOptimizer>(defaultOptimizer).CandidateGenerator);

        Assert.True(HostContract.TryCreateOptimizer("beam:4", "ems", out var optimizer, out error));
        Assert.Equal(string.Empty, error);
        var beam = Assert.IsType<BeamSearchOptimizer>(optimizer);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(beam.CandidateGenerator);

        Assert.True(HostContract.TryCreateOptimizer("greedy", "ems", out var greedy, out error));
        Assert.Equal(string.Empty, error);
        Assert.IsType<EmptyMaximalSpaceCandidateGenerator>(
            Assert.IsType<GreedyExtremePointsOptimizer>(greedy).CandidateGenerator);
    }

    [Theory]
    [InlineData("--optimizer")]
    [InlineData("--generator")]
    [InlineData("--layout")]
    [InlineData("--bogus")]
    public void HostCli_RejectsMalformedOptions(string arg)
    {
        Assert.False(HostCli.TryParse(new[] { arg }, out _, out var error));
        Assert.NotEqual(string.Empty, error);
    }
}
