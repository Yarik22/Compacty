using System.Text;
using Compacty.Palletization.Scanner;

namespace Compacty.Palletization.ScanPrototype;

internal sealed class CliOptions
{
    public string? CatalogPath { get; set; }
    public string? HostPath { get; set; }
    public string Optimizer { get; set; } = "beam:4";
    public List<string> Scans { get; } = [];
    public string? InputPath { get; set; }
    public bool ReadStdin { get; set; }
    public string? OutDir { get; set; }
    public bool Pretty { get; set; }
    public bool Help { get; set; }

    public static CliOptions Parse(string[] args)
    {
        var options = new CliOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "--help" or "-h")
            {
                options.Help = true;
                return options;
            }

            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                throw new PrototypeException(2, $"Unexpected argument '{arg}'.");
            }

            var equalsIndex = arg.IndexOf('=');
            var name = equalsIndex >= 0 ? arg[..equalsIndex] : arg;
            var inlineValue = equalsIndex >= 0 ? arg[(equalsIndex + 1)..] : null;

            string RequireValue()
            {
                if (inlineValue is not null)
                {
                    return inlineValue;
                }

                if (i + 1 >= args.Length)
                {
                    throw new PrototypeException(2, $"Option {name} requires a value.");
                }

                return args[++i];
            }

            switch (name)
            {
                case "--scan":
                    options.Scans.Add(RequireValue());
                    break;
                case "--input":
                    options.InputPath = RequireValue();
                    break;
                case "--catalog":
                    options.CatalogPath = RequireValue();
                    break;
                case "--host":
                    options.HostPath = RequireValue();
                    break;
                case "--optimizer":
                    options.Optimizer = RequireValue();
                    break;
                case "--out-dir":
                    options.OutDir = RequireValue();
                    break;
                case "--stdin":
                    EnsureNoValue(name, inlineValue);
                    options.ReadStdin = true;
                    break;
                case "--pretty":
                    EnsureNoValue(name, inlineValue);
                    options.Pretty = true;
                    break;
                default:
                    throw new PrototypeException(2, $"Unknown option '{name}'.");
            }
        }

        return options;
    }

    private static void EnsureNoValue(string name, string? inlineValue)
    {
        if (inlineValue is not null)
        {
            throw new PrototypeException(2, $"Option {name} does not take a value.");
        }
    }
}

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitIoError = 1;
    private const int ExitUsage = 2;

    public static int Main(string[] args)
    {
        try
        {
            var options = CliOptions.Parse(args);
            if (options.Help)
            {
                PrintUsage(Console.Out);
                return ExitOk;
            }

            var catalogPath = options.CatalogPath is not null
                ? PathLookup.ResolveExistingFile(options.CatalogPath)
                  ?? throw new PrototypeException(1, $"Catalog not found: {options.CatalogPath}")
                : Path.Combine(AppContext.BaseDirectory, "catalog.json");
            var catalog = ScanCatalog.Load(catalogPath);
            var host = HostRunner.ResolveHost(options.HostPath);
            var scans = CollectScans(options);
            var built = ScanRequestBuilder.Build(catalog, scans, options.Pretty);
            var responseJson = HostRunner.Run(host, built.RequestJson, options.Optimizer, options.Pretty);
            var summary = ResponseFormatter.Format(responseJson, built.ItemCount, built.TypeCount, built.PalletLabels);

            if (options.OutDir is { Length: > 0 } outDir)
            {
                WriteOutputFiles(outDir, built.RequestJson, responseJson);
            }

            Console.WriteLine(summary);
            return ExitOk;
        }
        catch (PrototypeException ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return ex.ExitCode;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return ExitIoError;
        }
    }

    private static List<string> CollectScans(CliOptions options)
    {
        var scans = new List<string>(options.Scans);
        if (options.InputPath is not null)
        {
            var inputPath = PathLookup.ResolveExistingFile(options.InputPath)
                ?? throw new PrototypeException(ExitIoError, $"Input file not found: {options.InputPath}");
            string[] lines;
            try
            {
                lines = File.ReadAllLines(inputPath, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new PrototypeException(ExitIoError, $"Cannot read input file '{options.InputPath}': {ex.Message}");
            }

            foreach (var line in lines)
            {
                AddLine(scans, line);
            }
        }

        if (options.ReadStdin)
        {
            ReadAllLines(scans);
        }

        var hasExplicitSource = options.Scans.Count > 0 || options.InputPath is not null || options.ReadStdin;
        if (hasExplicitSource)
        {
            return scans;
        }

        if (Console.IsInputRedirected)
        {
            ReadAllLines(scans);
            return scans;
        }

        Console.Error.WriteLine("Scan barcode and press Enter; empty line solves (Ctrl+C cancels):");
        while (true)
        {
            Console.Error.Write("> ");
            var line = Console.ReadLine();
            if (line is null)
            {
                break;
            }

            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                break;
            }

            AddLine(scans, trimmed);
        }

        return scans;
    }

    private static void ReadAllLines(List<string> scans)
    {
        string? line;
        while ((line = Console.ReadLine()) is not null)
        {
            AddLine(scans, line);
        }
    }

    private static void AddLine(List<string> scans, string line)
    {
        var code = line.Trim();
        if (code.Length == 0 || code.StartsWith('#'))
        {
            return;
        }

        scans.Add(code);
    }

    private static void WriteOutputFiles(string outDir, string requestJson, string responseJson)
    {
        try
        {
            var directory = Path.GetFullPath(outDir);
            Directory.CreateDirectory(directory);
            var requestPath = Path.Combine(directory, "scan_request.json");
            var responsePath = Path.Combine(directory, "host_response.json");
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            File.WriteAllText(requestPath, requestJson, utf8);
            File.WriteAllText(responsePath, responseJson, utf8);
            Console.WriteLine($"Written: {requestPath}");
            Console.WriteLine($"Written: {responsePath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PrototypeException(ExitIoError, $"Cannot write output to '{outDir}': {ex.Message}");
        }
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Compacty.Palletization.ScanPrototype — thin scanner → request → layout prototype");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine("  Compacty.Palletization.ScanPrototype [options]");
        writer.WriteLine();
        writer.WriteLine("Options:");
        writer.WriteLine("  --scan <code>        Barcode to scan (repeatable; EAN or DEMO:<typeId>)");
        writer.WriteLine("  --input <file>       Read barcodes from a text file (one per line, # comments)");
        writer.WriteLine("  --stdin              Read barcodes from stdin (one per line)");
        writer.WriteLine("  --catalog <file>     Product catalog JSON (default: catalog.json next to binary)");
        writer.WriteLine("  --host <path>        Path to Compacty.Palletization.Host (.exe or .dll)");
        writer.WriteLine("  --optimizer <spec>   Optimizer spec (default: beam:4; greedy, layer)");
        writer.WriteLine("  --out-dir <dir>      Write scan_request.json and host_response.json");
        writer.WriteLine("  --pretty             Pretty-print request/response JSON");
        writer.WriteLine("  --help               Show this help");
        writer.WriteLine();
        writer.WriteLine("Without --scan/--input/--stdin the tool reads codes interactively (empty line solves).");
        writer.WriteLine("Exit codes: 0 solved, 1 host/IO error, 2 usage/catalog/unknown barcode.");
    }
}
