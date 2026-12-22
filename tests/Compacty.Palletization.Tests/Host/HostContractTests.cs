using System.Text.Json;
using Compacty.Palletization.Host;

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
}
