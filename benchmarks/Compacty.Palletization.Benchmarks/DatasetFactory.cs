using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Benchmarks;

/// <summary>
/// Deterministic dataset factory. Datasets are fixed, seeded and reproducible across runs and
/// runtimes (the item sequence uses a 64-bit LCG, not System.Random). Each dataset maps 1:1 to a
/// JSON fixture written by <c>--generate</c> and re-readable through HostContract.BuildRequest.
/// </summary>
public static class DatasetFactory
{
    private static readonly IReadOnlyList<TypeDef> StandardTypes = new[]
    {
        new TypeDef("t0", 600, 400, 300),
        new TypeDef("t1", 400, 300, 200),
        new TypeDef("t2", 500, 400, 250),
        new TypeDef("t3", 300, 300, 300),
        new TypeDef("t4", 250, 200, 150),
        new TypeDef("t5", 450, 350, 250),
        new TypeDef("t6", 350, 300, 250),
        new TypeDef("t7", 200, 200, 200),
    };

    private static readonly IReadOnlyList<TypeDef> HomogeneousTypes = new[]
    {
        new TypeDef("box", 400, 300, 200),
    };

    private static readonly IReadOnlyList<TypeDef> HeightTypes = new[]
    {
        new TypeDef("h200", 500, 400, 200),
        new TypeDef("h300", 500, 400, 300),
        new TypeDef("h400", 500, 400, 400),
        new TypeDef("m250", 400, 300, 250),
        new TypeDef("s150", 300, 200, 150),
    };

    private static readonly IReadOnlyList<TypeDef> RestrictedTypes = new[]
    {
        new TypeDef("upright", 600, 400, 300, new[] { Orientation.WDH, Orientation.DWH }),
        new TypeDef("free", 400, 300, 200),
        new TypeDef("single", 500, 400, 250, new[] { Orientation.WDH }),
        new TypeDef("cube", 300, 300, 300),
    };

    private static readonly IReadOnlyList<TypeDef> MultiTypes = new[]
    {
        new TypeDef("a", 600, 400, 300),
        new TypeDef("b", 400, 300, 200),
        new TypeDef("c", 500, 400, 250),
        new TypeDef("d", 300, 300, 300),
        new TypeDef("e", 250, 200, 150),
        new TypeDef("f", 450, 350, 250),
    };

    private static readonly IReadOnlyList<TypeDef> PaddedTypes = new[]
    {
        new TypeDef("p1", 600, 400, 300, Tags: new[] { "needs-pad" }),
        new TypeDef("p2", 400, 300, 200),
        new TypeDef("p3", 500, 400, 250, Tags: new[] { "needs-pad" }),
        new TypeDef("p4", 300, 300, 300),
        new TypeDef("p5", 250, 200, 150),
    };

    private static readonly IReadOnlyList<PalletDef> StandardPallets = new[]
    {
        new PalletDef("p1", 1200, 800, 1800),
        new PalletDef("p2", 1200, 800, 1800),
        new PalletDef("p3", 1200, 800, 1800),
    };

    private static readonly IReadOnlyList<PalletDef> MixedPallets = new[]
    {
        new PalletDef("p1", 1200, 800, 1800),
        new PalletDef("p2", 1200, 800, 1500),
        new PalletDef("p3", 800, 600, 1200),
        new PalletDef("p4", 1200, 1000, 1800),
    };

    public static IReadOnlyList<string> Names { get; } = new[]
    {
        "mixed-100",
        "mixed-300",
        "homogeneous-200",
        "heights-150",
        "restricted-100",
        "multipallet-120",
        "padded-100",
    };

    public static PalletizationRequest Build(string name) => name switch
    {
        "mixed-100" => BuildRequest(name, 1, 100, StandardTypes, StandardPallets, BalancedSettings()),
        "mixed-300" => BuildRequest(name, 2, 300, StandardTypes, StandardPallets, BalancedSettings()),
        "homogeneous-200" => BuildRequest(name, 3, 200, HomogeneousTypes, StandardPallets, BalancedSettings()),
        "heights-150" => BuildRequest(name, 4, 150, HeightTypes, StandardPallets, BalancedSettings()),
        "restricted-100" => BuildRequest(name, 5, 100, RestrictedTypes, StandardPallets, BalancedSettings()),
        "multipallet-120" => BuildRequest(name, 6, 120, MultiTypes, MixedPallets, BalancedSettings()),
        "padded-100" => BuildRequest(name, 7, 100, PaddedTypes, StandardPallets, BalancedSettings()),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, $"Unknown dataset '{name}'."),
    };

    private static PalletizationRequest BuildRequest(
        string name,
        int seed,
        int itemCount,
        IReadOnlyList<TypeDef> types,
        IReadOnlyList<PalletDef> pallets,
        PalletizationSettings settings)
    {
        var itemTypes = types
            .Select(t => new ItemType(
                new ItemTypeId(t.Id),
                new Size3(t.W, t.D, t.H),
                t.Orientations is null ? OrientationSet.All : OrientationSet.From(t.Orientations),
                t.Tags))
            .ToList();

        var palletSpecs = pallets
            .Select(p => new PalletSpec(new PalletId(p.Id), p.W, p.D, p.H))
            .ToList();

        var lcg = new Lcg((ulong)seed);
        var items = new List<Item>(itemCount);
        for (var i = 0; i < itemCount; i++)
        {
            var type = types[lcg.Next(types.Count)];
            items.Add(new Item(new ItemId($"i{i + 1}"), new ItemTypeId(type.Id)));
        }

        return new PalletizationRequest(itemTypes, items, settings, palletSpecs);
    }

    private static PalletizationSettings BalancedSettings() => new(
        new SupportSettings(Ratio.Create(4, 5), Ratio.Create(1, 20)),
        new BoundarySettings(0, 0),
        new ToleranceGates(Ratio.Create(1, 3), Ratio.Create(1, 4), 50),
        new ChunkSettings(200_000_000));

    private sealed record TypeDef(
        string Id,
        int W,
        int D,
        int H,
        Orientation[]? Orientations = null,
        string[]? Tags = null);

    private sealed record PalletDef(string Id, int W, int D, int H);

    /// <summary>Deterministic 64-bit linear congruential generator (MMIX constants).</summary>
    private struct Lcg
    {
        private ulong _state;

        public Lcg(ulong seed) => _state = seed | 1;

        public int Next(int maxExclusive)
        {
            _state = (_state * 6364136223846793005UL) + 1442695040888963407UL;
            return (int)((_state >> 33) % (uint)maxExclusive);
        }
    }
}
