using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Host;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Rules;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Tests.Optimization;

public sealed class AutoOrientationPolicyTests
{
    [Fact]
    public void MissingExplicitList_RestrictsAutoToUprightOnly()
    {
        var type = new ItemType(
            new ItemTypeId("box"),
            new Size3(400, 300, 200),
            OrientationSet.All,
            allowedOrientationsExplicit: false);
        var item = new Item(new ItemId("i1"), new ItemTypeId("box"));
        var catalog = new ItemCatalog(new[] { type }, new[] { item });

        var widths = catalog.GetAllowedOrientations(item.Id);
        var auto = AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id);

        Assert.Equal(OrientationSet.All, widths);
        Assert.Equal(OrientationSet.Upright, auto);
    }

    [Fact]
    public void ExplicitTypeList_IsUsedAsIs()
    {
        var explicitOrientations = OrientationSet.From(Orientation.WDH, Orientation.WHD);
        var type = new ItemType(
            new ItemTypeId("box"),
            new Size3(400, 300, 200),
            explicitOrientations,
            allowedOrientationsExplicit: true);
        var item = new Item(new ItemId("i1"), new ItemTypeId("box"));
        var catalog = new ItemCatalog(new[] { type }, new[] { item });

        var auto = AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id);

        Assert.Equal(explicitOrientations, auto);
    }

    [Fact]
    public void ExplicitAllList_RemainsExplicitAll()
    {
        var type = new ItemType(
            new ItemTypeId("box"),
            new Size3(400, 300, 200),
            OrientationSet.All,
            allowedOrientationsExplicit: true);
        var item = new Item(new ItemId("i1"), new ItemTypeId("box"));
        var catalog = new ItemCatalog(new[] { type }, new[] { item });

        Assert.Equal(OrientationSet.All, AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id));
    }

    [Fact]
    public void ItemOverride_WinsOverTypeDefault()
    {
        var type = new ItemType(
            new ItemTypeId("box"),
            new Size3(400, 300, 200),
            OrientationSet.All,
            allowedOrientationsExplicit: false);
        var overrideOrientations = OrientationSet.From(Orientation.WHD);
        var item = new Item(
            new ItemId("i1"),
            new ItemTypeId("box"),
            allowedOrientationsOverride: overrideOrientations);
        var catalog = new ItemCatalog(new[] { type }, new[] { item });

        Assert.Equal(overrideOrientations, AutoOrientationPolicy.GetAllowedOrientations(catalog, item.Id));
    }

    [Fact]
    public void HostRequestWithoutAllowedOrientations_IsNotExplicit_ButManualValidationStillAllowsAll()
    {
        const string json = """
        {
          "pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1200}],
          "itemTypes":[{"id":"box","size":{"width":400,"depth":300,"height":200}}],
          "items":[{"id":"i1","typeId":"box"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        var request = HostContract.BuildRequest(json);
        var type = Assert.Single(request.ItemTypes);
        Assert.False(type.AllowedOrientationsExplicit);
        Assert.Equal(OrientationSet.All, type.AllowedOrientations);

        var problem = TestHelpers.Problem(request.Pallets, request.ItemTypes, request.Items, request.Settings);
        var orientationCheck = AutoOrientationPolicy.GetAllowedOrientations(problem.Catalog, new ItemId("i1"));
        Assert.Equal(OrientationSet.Upright, orientationCheck);

        var manualLayout = new FinalLayout(
            new[]
            {
                new PalletLayout(
                    problem.Pallets[0],
                    new[] { new Placement(new ItemId("i1"), new PalletId("p1"), Orientation.WHD, Vec3.Zero) }),
            },
            Array.Empty<ItemId>());
        var validation = new LayoutValidator().Validate(manualLayout, problem, RuleSet.Default);
        Assert.True(validation.IsValid, string.Join(" | ", validation.Violations.Select(v => v.Message)));
    }

    [Fact]
    public void HostRequestWithExplicitAllowedOrientations_MarksTypeExplicit()
    {
        const string json = """
        {
          "pallets":[{"id":"p1","width":1200,"depth":800,"maxHeight":1200}],
          "itemTypes":[{"id":"box","size":{"width":400,"depth":300,"height":200},"allowedOrientations":["WDH","WHD"]}],
          "items":[{"id":"i1","typeId":"box"}],
          "settings":{
            "support":{"minSupportRatio":"1","supportTolerance":"0"},
            "boundaries":{"overhangToleranceMm":0,"heightToleranceMm":0},
            "gates":{"perimeterMax":null,"topDeviationMax":null,"topEpsilonMm":0},
            "chunk":{"maxChunkVolumeMm3":1000000000}
          }
        }
        """;

        var request = HostContract.BuildRequest(json);
        var type = Assert.Single(request.ItemTypes);
        Assert.True(type.AllowedOrientationsExplicit);
        Assert.Equal(OrientationSet.From(Orientation.WDH, Orientation.WHD), type.AllowedOrientations);
    }
}
