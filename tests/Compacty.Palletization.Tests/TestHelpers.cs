namespace Compacty.Palletization.Tests;

internal static class TestHelpers
{
    public static PalletizationSettings DefaultSettings(
        int overhangToleranceMm = 0,
        int heightToleranceMm = 0,
        long maxChunkVolume = 1_000_000_000_000L,
        Ratio? minSupportRatio = null,
        Ratio? supportTolerance = null,
        Ratio? perimeterMax = null,
        Ratio? topDeviationMax = null,
        int topEpsilonMm = 0) =>
        new(
            new SupportSettings(minSupportRatio ?? Ratio.One, supportTolerance ?? Ratio.Zero),
            new BoundarySettings(overhangToleranceMm, heightToleranceMm),
            new ToleranceGates(perimeterMax, topDeviationMax, topEpsilonMm),
            new ChunkSettings(maxChunkVolume));

    public static Ratio R(long numerator, long denominator = 1) => Ratio.Create(numerator, denominator);

    public static PalletSpec Pallet(string id, int width = 1200, int depth = 800, int maxHeight = 1800) =>
        new(new PalletId(id), width, depth, maxHeight);

    public static ItemType Type(
        string id,
        int width,
        int depth,
        int height,
        OrientationSet? orientations = null,
        IEnumerable<string>? tags = null,
        IReadOnlyDictionary<string, string>? properties = null) =>
        new(
            new ItemTypeId(id),
            new Size3(width, depth, height),
            orientations ?? OrientationSet.All,
            tags,
            properties,
            allowedOrientationsExplicit: orientations is not null);

    public static Item Item(
        string id,
        string typeId,
        OrientationSet? orientations = null,
        IEnumerable<string>? tags = null) =>
        new(new ItemId(id), new ItemTypeId(typeId), orientations, tags);

    public static ItemType[] TypesFor(params (string TypeId, int Width, int Depth, int Height)[] specs) =>
        specs.Select(s => Type(s.TypeId, s.Width, s.Depth, s.Height)).ToArray();

    public static Item[] ItemsOfType(string typeId, int count, string prefix = "item")
    {
        var result = new Item[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = Item($"{prefix}-{i + 1}", typeId);
        }

        return result;
    }

    public static PalletizationRequest Request(
        IEnumerable<ItemType> types,
        IEnumerable<Item> items,
        PalletizationSettings? settings = null,
        IEnumerable<PalletSpec>? pallets = null,
        RuleSet? rules = null) =>
        new(
            types.ToList(),
            items.ToList(),
            settings ?? DefaultSettings(),
            pallets?.ToList(),
            rules);

    public static PalletizationProblem Problem(
        IEnumerable<PalletSpec>? pallets,
        IEnumerable<ItemType> types,
        IEnumerable<Item> items,
        PalletizationSettings? settings = null) =>
        new(
            pallets?.ToList() ?? new List<PalletSpec> { PalletSpec.Default() },
            types.ToList(),
            items.ToList(),
            settings ?? DefaultSettings());

    public static PalletizationResult Solve(
        IEnumerable<ItemType> types,
        IEnumerable<Item> items,
        PalletizationSettings? settings = null,
        IEnumerable<PalletSpec>? pallets = null,
        RuleSet? rules = null) =>
        new PalletizationEngine().Solve(Request(types, items, settings, pallets, rules));

    /// <summary>Re-validates a result with a fresh validator and asserts zero hard-constraint violations.</summary>
    public static void AssertValid(PalletizationResult result, PalletizationRequest request)
    {
        Assert.NotNull(result.FinalLayout);
        Assert.NotNull(result.Evaluation);
        var pallets = request.Pallets ?? new List<PalletSpec> { PalletSpec.Default() };
        var problem = Problem(pallets, request.ItemTypes, request.Items, request.Settings);
        var rules = request.Rules ?? RuleSet.Default;
        var validation = new LayoutValidator().Validate(result.FinalLayout!, problem, rules);
        Assert.True(
            validation.IsValid,
            "Independent validator reported violations: " +
            string.Join(" | ", validation.Violations.Select(v => $"{v.Code}: {v.Message}")));
        Assert.Empty(result.Evaluation!.Violations);
    }

    public static IReadOnlyList<ItemId> PickedItemIds(PalletizationResult result) =>
        result.PickingPlan!.Chunks.SelectMany(c => c.Steps).Select(s => s.ItemId).ToList();

    public static Placement Place(string itemId, string palletId, int x, int y, int z, Orientation orientation = Orientation.WDH) =>
        new(new ItemId(itemId), new PalletId(palletId), orientation, new Vec3(x, y, z));
}
