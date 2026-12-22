using BenchmarkDotNet.Attributes;
using Compacty.Palletization.Api;

namespace Compacty.Palletization.Benchmarks;

/// <summary>BenchmarkDotNet time benchmarks over the deterministic datasets.</summary>
[MemoryDiagnoser]
public class EngineBenchmarks
{
    private readonly Dictionary<string, PalletizationRequest> _requests = new(StringComparer.Ordinal);

    [ParamsSource(nameof(DatasetNames))]
    public string Dataset { get; set; } = string.Empty;

    public static IEnumerable<string> DatasetNames => DatasetFactory.Names;

    [GlobalSetup]
    public void Setup()
    {
        foreach (var name in DatasetFactory.Names)
        {
            _requests[name] = DatasetFactory.Build(name);
        }
    }

    [Benchmark]
    public PalletizationResult Solve() => new PalletizationEngine().Solve(_requests[Dataset]);
}
