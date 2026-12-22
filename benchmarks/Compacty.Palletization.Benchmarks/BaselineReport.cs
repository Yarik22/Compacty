using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Compacty.Palletization.Api;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Benchmarks;

/// <summary>
/// Runs the engine on every dataset and writes a reproducible baseline report (Markdown + JSON) with
/// M-01…M-09. Returns exit code 0 when every dataset fits the ≤ 10 s budget, 1 otherwise.
/// </summary>
public static class BaselineReport
{
    private const int WarmupRuns = 20;
    private const int RunsPerDataset = 7;
    private const double TimeBudgetMs = 10_000;

    public static int Run()
    {
        var rows = new List<Row>(DatasetFactory.Names.Count);
        foreach (var name in DatasetFactory.Names)
        {
            var request = DatasetFactory.Build(name);
            var engine = new PalletizationEngine();

            // Warm up JIT and allocators (enough iterations for tiered JIT to reach the optimized tier)
            // so min/max/median reflect steady-state performance, matching BenchmarkDotNet's warmup.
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
            rows.Add(Row.From(name, request, last, times));
        }

        var dir = RepoLayout.ArtifactsDirectory;
        Directory.CreateDirectory(dir);
        var markdownPath = Path.Combine(dir, "baseline.md");
        var jsonPath = Path.Combine(dir, "baseline.json");
        File.WriteAllText(markdownPath, BuildMarkdown(rows));
        File.WriteAllText(
            jsonPath,
            JsonSerializer.Serialize(
                rows,
                new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

        foreach (var row in rows)
        {
            Console.WriteLine(
                $"{row.Name,-18} {row.PlacedCount,3}/{row.TotalItemCount} placed  " +
                $"median {row.MedianMs,9:F1} ms  (min {row.MinMs:F1}, max {row.MaxMs:F1})");
        }

        Console.WriteLine();
        Console.WriteLine($"Report written to {markdownPath}");
        Console.WriteLine($"Baseline JSON written to {jsonPath}");

        var withinBudget = rows.All(r => r.MedianMs <= TimeBudgetMs);
        if (!withinBudget)
        {
            Console.WriteLine("WARNING: at least one dataset exceeds the 10 s time budget.");
        }

        return withinBudget ? 0 : 1;
    }

    private static string BuildMarkdown(List<Row> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Compacty Palletization Benchmark Baseline");
        sb.AppendLine();
        sb.Append("> Generated ")
            .Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            .Append(" UTC. Runs per dataset: ")
            .Append(RunsPerDataset)
            .AppendLine(". Time budget: ≤ 10 s (M-01).");
        sb.AppendLine();
        sb.AppendLine("## Time and placement (M-01, M-05…M-07)");
        sb.AppendLine();
        sb.AppendLine("| Dataset | Items | Pallets | Status | Placed | Used pallets | Violations | Time (median) | Time (min–max) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
        {
            sb.Append("| ").Append(r.Name)
                .Append(" | ").Append(r.ItemCount)
                .Append(" | ").Append(r.PalletCount)
                .Append(" | ").Append(r.Status)
                .Append(" | ").Append(r.PlacedCount).Append('/').Append(r.TotalItemCount)
                .Append(" | ").Append(r.UsedPalletCount)
                .Append(" | ").Append(r.Violations)
                .Append(" | ").Append(r.MedianMs.ToString("F1", CultureInfo.InvariantCulture)).Append(" ms")
                .Append(" | ").Append(r.MinMs.ToString("F1", CultureInfo.InvariantCulture))
                .Append("–").Append(r.MaxMs.ToString("F1", CultureInfo.InvariantCulture)).Append(" ms |")
                .AppendLine();
        }

        sb.AppendLine();
        sb.AppendLine("## Shape metrics (M-02…M-04, M-08…M-09)");
        sb.AppendLine();
        sb.AppendLine("| Dataset | FreeSpace (worst) | FreeSpace (weighted) | FreeSpace (total) | Perimeter (worst) | Top dev. (worst) | Imbalance | Occupancies (pallet=ratio) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
        {
            sb.Append("| ").Append(r.Name)
                .Append(" | ").Append(r.WorstFreeSpace)
                .Append(" | ").Append(r.WeightedFreeSpace)
                .Append(" | ").Append(r.TotalFreeSpace)
                .Append(" | ").Append(r.WorstPerimeter)
                .Append(" | ").Append(r.WorstTopDeviation)
                .Append(" | ").Append(r.Imbalance)
                .Append(" | ").Append(r.Occupancies).Append(" |")
                .AppendLine();
        }

        return sb.ToString();
    }

    private static string RatioText(Ratio ratio) => ratio.ToString();

    private static string RatioText(Ratio? ratio) => ratio is { } value ? value.ToString() : "n/a";

    private sealed record Row(
        string Name,
        int ItemCount,
        int PalletCount,
        string Status,
        int PlacedCount,
        int TotalItemCount,
        int UnplacedCount,
        int UsedPalletCount,
        int Violations,
        double MedianMs,
        double MinMs,
        double MaxMs,
        string WorstFreeSpace,
        string WeightedFreeSpace,
        string TotalFreeSpace,
        string WorstPerimeter,
        string WorstTopDeviation,
        string Imbalance,
        string Occupancies)
    {
        public static Row From(
            string name,
            PalletizationRequest request,
            PalletizationResult result,
            List<double> sortedTimes)
        {
            var eval = result.Evaluation!;
            var aggregate = eval.Aggregate;
            var palletCount = (request.Pallets ?? new List<PalletSpec> { PalletSpec.Default() }).Count;
            var occupancies = string.Join(
                "; ",
                eval.PalletMetrics
                    .Where(p => p.IsUsed)
                    .Select(p => $"{p.Pallet.Id.Value}={RatioText(p.Occupancy)}"));

            return new Row(
                name,
                request.Items.Count,
                palletCount,
                eval.Status.ToString(),
                eval.PlacedCount,
                eval.TotalItemCount,
                eval.TotalItemCount - eval.PlacedCount,
                aggregate.UsedPalletCount,
                eval.Violations.Count,
                sortedTimes[sortedTimes.Count / 2],
                sortedTimes[0],
                sortedTimes[^1],
                RatioText(aggregate.WorstFreeSpace),
                RatioText(aggregate.WeightedFreeSpace),
                RatioText(aggregate.TotalFreeSpace),
                RatioText(aggregate.WorstPerimeter),
                RatioText(aggregate.WorstTopDeviation),
                RatioText(aggregate.Imbalance),
                occupancies);
        }
    }
}
