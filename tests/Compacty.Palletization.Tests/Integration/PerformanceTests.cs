using System.Diagnostics;

namespace Compacty.Palletization.Tests;

public class PerformanceTests
{
    private static readonly (int Width, int Depth, int Height)[] Sizes =
    {
        (600, 400, 300), (400, 300, 200), (500, 400, 250), (300, 300, 300),
        (250, 200, 150), (450, 350, 250), (350, 300, 250), (200, 200, 200),
    };

    private static PalletizationRequest BuildRequest(int itemCount)
    {
        var types = Sizes
            .Select((s, i) => TestHelpers.Type($"t{i}", s.Width, s.Depth, s.Height))
            .ToArray();
        var items = Enumerable.Range(0, itemCount)
            .Select(i => TestHelpers.Item($"i{i + 1}", $"t{i % Sizes.Length}"))
            .ToArray();
        var pallets = Enumerable.Range(1, 3)
            .Select(i => TestHelpers.Pallet($"p{i}", 1200, 800, 1800))
            .ToArray();
        var settings = TestHelpers.DefaultSettings(
            minSupportRatio: TestHelpers.R(4, 5),
            supportTolerance: TestHelpers.R(1, 20),
            perimeterMax: TestHelpers.R(1, 3),
            topDeviationMax: TestHelpers.R(1, 4),
            topEpsilonMm: 50,
            maxChunkVolume: 200_000_000);
        return TestHelpers.Request(types, items, settings, pallets);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(300)]
    public void Solve_MixedLoad_FitsPerformanceBudget(int itemCount)
    {
        var request = BuildRequest(itemCount);
        var engine = new PalletizationEngine();

        var stopwatch = Stopwatch.StartNew();
        var result = engine.Solve(request);
        stopwatch.Stop();

        Assert.NotEqual(PalletizationStatus.InvalidInput, result.Status);
        Assert.NotEqual(PalletizationStatus.Cancelled, result.Status);
        Assert.Equal(itemCount, result.Diagnostics!.ItemsProcessed);
        Assert.True(result.Evaluation!.PlacedCount > 0);
        TestHelpers.AssertValid(result, request);
        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(10),
            $"Solving {itemCount} items took {stopwatch.Elapsed.TotalSeconds:F2} s, exceeding the 10 s budget.");
    }
}
