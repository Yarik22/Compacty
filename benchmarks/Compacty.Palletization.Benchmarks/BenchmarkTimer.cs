using System.Diagnostics;
using Compacty.Palletization.Api;

namespace Compacty.Palletization.Benchmarks;

/// <summary>Deterministic warmup-and-measure loop shared by report and comparison modes.</summary>
internal static class BenchmarkTimer
{
    public static List<double> Measure(
        PalletizationEngine engine,
        PalletizationRequest request,
        int warmupRuns,
        int runs,
        out PalletizationResult last)
    {
        // Warm up JIT and allocators (enough iterations for tiered JIT to reach the optimized tier)
        // so min/max/median reflect steady-state performance, matching BenchmarkDotNet's warmup.
        for (var i = 0; i < warmupRuns; i++)
        {
            _ = engine.Solve(request);
        }

        var times = new List<double>(runs);
        last = null!;
        for (var i = 0; i < runs; i++)
        {
            var sw = Stopwatch.StartNew();
            last = engine.Solve(request);
            sw.Stop();
            times.Add(sw.Elapsed.TotalMilliseconds);
        }

        times.Sort();
        return times;
    }
}
