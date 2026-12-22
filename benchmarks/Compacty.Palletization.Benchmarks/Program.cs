using BenchmarkDotNet.Running;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Benchmarks;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "--generate", StringComparison.Ordinal))
        {
            DatasetStore.WriteAll();
            return 0;
        }

        if (args.Length > 0 && string.Equals(args[0], "--baseline", StringComparison.Ordinal))
        {
            return BaselineReport.Run();
        }

        if (args.Length > 0 && string.Equals(args[0], "--compare", StringComparison.Ordinal))
        {
            var beamWidth = BeamSearchOptimizer.DefaultBeamWidth;
            if (args.Length > 1 && !int.TryParse(args[1], out beamWidth))
            {
                Console.WriteLine("Usage: --compare [beamWidth]");
                return 1;
            }

            return StrategyComparison.Run(beamWidth);
        }

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        return 0;
    }
}
