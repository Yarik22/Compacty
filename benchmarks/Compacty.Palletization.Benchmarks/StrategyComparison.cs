using System.Diagnostics;
using System.Globalization;
using Compacty.Palletization.Api;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Benchmarks;

/// <summary>Runs Greedy and Beam Search on every dataset and prints quality/time comparison.</summary>
public static class StrategyComparison
{
    private const int WarmupRuns = 5;
    private const int RunsPerDataset = 3;

    public static int Run(int beamWidth)
    {
        if (beamWidth <= 0)
        {
            Console.WriteLine("Beam width must be positive.");
            return 1;
        }

        var optimizers = new (string Name, IPlacementOptimizer Optimizer)[]
        {
            ("greedy", new GreedyExtremePointsOptimizer()),
            ($"beam-{beamWidth}", new BeamSearchOptimizer(beamWidth)),
        };

        Console.WriteLine(
            $"{"Dataset",-18} {"Strategy",-8} {"Placed",9} {"Status",-28} {"Viol",4} " +
            $"{"WorstFree",10} {"Imbalance",10} {"MedianMs",10}");

        foreach (var name in DatasetFactory.Names)
        {
            var request = DatasetFactory.Build(name);
            foreach (var (strategy, optimizer) in optimizers)
            {
                var engine = new PalletizationEngine(optimizer);
                for (var i = 0; i < WarmupRuns; i++)
                {
                    _ = engine.Solve(request);
                }

                var times = new List<double>(RunsPerDataset);
                PalletizationResult last = null!;
                for (var i = 0; i < RunsPerDataset; i++)
                {
                    var sw = Stopwatch.StartNew();
                    last = engine.Solve(request);
                    sw.Stop();
                    times.Add(sw.Elapsed.TotalMilliseconds);
                }

                times.Sort();
                var eval = last.Evaluation!;
                var aggregate = eval.Aggregate;
                Console.WriteLine(
                    $"{name,-18} {strategy,-8} " +
                    $"{eval.PlacedCount,4}/{eval.TotalItemCount,-4} " +
                    $"{eval.Status,-28} {eval.Violations.Count,4} " +
                    $"{aggregate.WorstFreeSpace?.ToString() ?? "n/a",10} " +
                    $"{aggregate.Imbalance?.ToString() ?? "n/a",10} " +
                    $"{times[times.Count / 2].ToString("F1", CultureInfo.InvariantCulture),10}");
            }
        }

        return 0;
    }
}
