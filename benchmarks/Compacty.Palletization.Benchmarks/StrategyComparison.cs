using System.Globalization;
using System.Text;
using System.Text.Json;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Benchmarks;

/// <summary>
/// Runs Greedy, Beam Search and Layer-Based with both candidate generators (extreme points and
/// empty maximal spaces) on every dataset, prints a quality/time comparison and writes
/// <c>artifacts/benchmarks/compare.md</c> and <c>compare.json</c>.
/// </summary>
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
            ("greedy/ep", new GreedyExtremePointsOptimizer(new ExtremePointCandidateGenerator())),
            ($"beam-{beamWidth}/ep", new BeamSearchOptimizer(beamWidth, new ExtremePointCandidateGenerator())),
            ("layer/ep", new LayerBasedOptimizer(new ExtremePointCandidateGenerator())),
            ("greedy/ems", new GreedyExtremePointsOptimizer(new EmptyMaximalSpaceCandidateGenerator())),
            ($"beam-{beamWidth}/ems", new BeamSearchOptimizer(beamWidth, new EmptyMaximalSpaceCandidateGenerator())),
            ("layer/ems", new LayerBasedOptimizer(new EmptyMaximalSpaceCandidateGenerator())),
        };

        var rows = new List<Row>(DatasetFactory.Names.Count * optimizers.Length);

        Console.WriteLine(
            $"{"Dataset",-18} {"Strategy",-14} {"Placed",9} {"Status",-28} {"Viol",4} " +
            $"{"WorstFree",10} {"Imbalance",10} {"MedianMs",10}");

        foreach (var name in DatasetFactory.Names)
        {
            var request = DatasetFactory.Build(name);
            foreach (var (strategy, optimizer) in optimizers)
            {
                var engine = new PalletizationEngine(optimizer);
                var times = BenchmarkTimer.Measure(engine, request, WarmupRuns, RunsPerDataset, out var last);
                var row = Row.From(name, strategy, request, last, times);
                rows.Add(row);

                Console.WriteLine(
                    $"{name,-18} {strategy,-14} " +
                    $"{row.PlacedCount,4}/{row.TotalItemCount,-4} " +
                    $"{row.Status,-28} {row.Violations,4} " +
                    $"{row.WorstFreeSpace,10} {row.Imbalance,10} " +
                    $"{row.MedianMs.ToString("F1", CultureInfo.InvariantCulture),10}");
            }
        }

        var dir = RepoLayout.ArtifactsDirectory;
        Directory.CreateDirectory(dir);
        var markdownPath = Path.Combine(dir, "compare.md");
        var jsonPath = Path.Combine(dir, "compare.json");
        File.WriteAllText(markdownPath, BuildMarkdown(rows, beamWidth));
        File.WriteAllText(
            jsonPath,
            JsonSerializer.Serialize(
                rows,
                new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

        Console.WriteLine();
        Console.WriteLine($"Report written to {markdownPath}");
        Console.WriteLine($"Comparison JSON written to {jsonPath}");
        return 0;
    }

    private static string BuildMarkdown(List<Row> rows, int beamWidth)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Compacty Strategy Comparison");
        sb.AppendLine();
        sb.Append("> Generated ")
            .Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            .Append(" UTC. Beam width: ")
            .Append(beamWidth)
            .Append(". Generators: /ep = extreme points + box-top anchors, /ems = empty maximal spaces. Runs per dataset: ")
            .Append(RunsPerDataset)
            .AppendLine(". Time budget: ≤ 10 s.");
        sb.AppendLine();
        sb.AppendLine("| Dataset | Strategy | Placed | Status | Violations | Worst Free Space | Imbalance | Worst Perimeter | Worst Top Deviation | Median ms | Min–Max ms |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
        {
            sb.Append("| ").Append(r.Dataset)
                .Append(" | ").Append(r.Strategy)
                .Append(" | ").Append(r.PlacedCount).Append('/').Append(r.TotalItemCount)
                .Append(" | ").Append(r.Status)
                .Append(" | ").Append(r.Violations)
                .Append(" | ").Append(r.WorstFreeSpace)
                .Append(" | ").Append(r.Imbalance)
                .Append(" | ").Append(r.WorstPerimeter)
                .Append(" | ").Append(r.WorstTopDeviation)
                .Append(" | ").Append(r.MedianMs.ToString("F1", CultureInfo.InvariantCulture)).Append(" ms")
                .Append(" | ").Append(r.MinMs.ToString("F1", CultureInfo.InvariantCulture))
                .Append("–").Append(r.MaxMs.ToString("F1", CultureInfo.InvariantCulture)).Append(" ms |")
                .AppendLine();
        }

        return sb.ToString();
    }

    private sealed record Row(
        string Dataset,
        string Strategy,
        int PlacedCount,
        int TotalItemCount,
        string Status,
        int Violations,
        string WorstFreeSpace,
        string Imbalance,
        string WorstPerimeter,
        string WorstTopDeviation,
        double MedianMs,
        double MinMs,
        double MaxMs)
    {
        public static Row From(
            string dataset,
            string strategy,
            PalletizationRequest request,
            PalletizationResult result,
            List<double> sortedTimes)
        {
            var evaluation = result.Evaluation!;
            var aggregate = evaluation.Aggregate;
            return new Row(
                dataset,
                strategy,
                evaluation.PlacedCount,
                request.Items.Count,
                evaluation.Status.ToString(),
                evaluation.Violations.Count,
                RatioText(aggregate.WorstFreeSpace),
                RatioText(aggregate.Imbalance),
                RatioText(aggregate.WorstPerimeter),
                RatioText(aggregate.WorstTopDeviation),
                sortedTimes[sortedTimes.Count / 2],
                sortedTimes[0],
                sortedTimes[^1]);
        }

        private static string RatioText(Ratio? ratio) =>
            ratio is { } value ? value.ToString() : "n/a";
    }
}
