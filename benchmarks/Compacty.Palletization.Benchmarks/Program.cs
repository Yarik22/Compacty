using BenchmarkDotNet.Running;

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

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        return 0;
    }
}
