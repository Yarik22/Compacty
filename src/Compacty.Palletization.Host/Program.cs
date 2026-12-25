using System.Text;
using Compacty.Palletization.Host;
using Compacty.Palletization.Optimization;

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitIoError = 1;
    private const int ExitUsage = 2;

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return ExitUsage;
            }

            if (!HostCli.TryParse(args, out var cli, out var cliError))
            {
                Console.Error.WriteLine(cliError);
                PrintUsage();
                return ExitUsage;
            }

            if (!HostContract.TryCreateOptimizer(
                    cli.OptimizerSpec,
                    cli.GeneratorSpec,
                    out var optimizer,
                    out var optimizerError) ||
                optimizer is null)
            {
                Console.Error.WriteLine(optimizerError);
                PrintUsage();
                return ExitUsage;
            }

            if (cli.Stdio)
            {
                return RunStdio(cli, optimizer);
            }

            if (cli.Positionals.Count < 1 || cli.Positionals.Count > 2)
            {
                PrintUsage();
                return ExitUsage;
            }

            var requestPath = cli.Positionals[0];
            var responsePath = cli.Positionals.Count == 2 ? cli.Positionals[1] : null;

            var requestJson = TryReadText(requestPath, out var requestReadError);
            if (requestJson is null)
            {
                ReportInputReadError("request", requestPath, requestReadError!, responsePath, cli.Pretty);
                return ExitIoError;
            }

            string? layoutJson = null;
            if (cli.LayoutSpec is not null)
            {
                layoutJson = TryReadText(cli.LayoutSpec, out var layoutReadError);
                if (layoutJson is null)
                {
                    ReportInputReadError("layout", cli.LayoutSpec, layoutReadError!, responsePath, cli.Pretty);
                    return ExitIoError;
                }
            }

            var response = layoutJson is null
                ? HostContract.SolveToJson(requestJson, cli.Pretty, optimizer)
                : HostContract.EvaluateLayoutToJson(requestJson, layoutJson, cli.Pretty);

            if (responsePath is null)
            {
                Console.Out.Write(response);
                return ExitOk;
            }

            try
            {
                WriteFile(responsePath, response);
                return ExitOk;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Console.Error.WriteLine($"Cannot write response file '{responsePath}': {ex.Message}");
                return ExitIoError;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return ExitIoError;
        }
    }

    private static int RunStdio(HostCliOptions cli, IPlacementOptimizer optimizer)
    {
        var requestJson = Console.In.ReadToEnd();
        string responseJson;
        if (cli.LayoutSpec is null)
        {
            responseJson = HostContract.SolveToJson(requestJson, cli.Pretty, optimizer);
        }
        else
        {
            var layoutJson = TryReadText(cli.LayoutSpec, out var readError);
            if (layoutJson is null)
            {
                Console.Error.WriteLine($"Cannot read layout file '{cli.LayoutSpec}': {readError}");
                return ExitIoError;
            }

            responseJson = HostContract.EvaluateLayoutToJson(requestJson, layoutJson, cli.Pretty);
        }

        Console.Out.Write(responseJson);
        return ExitOk;
    }

    private static void ReportInputReadError(
        string kind,
        string path,
        string errorMessage,
        string? responsePath,
        bool pretty)
    {
        if (responsePath is not null)
        {
            TryWrite(
                responsePath,
                HostContract.ProtocolErrorJson(
                    HostContract.ErrorInvalidRequest,
                    $"Cannot read {kind} file '{path}': {errorMessage}",
                    pretty));
        }
        else
        {
            Console.Error.WriteLine(errorMessage);
        }
    }

    private static string? TryReadText(string path, out string? errorMessage)
    {
        try
        {
            errorMessage = null;
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            errorMessage = ex.Message;
            return null;
        }
    }

    private static void WriteFile(string path, string content)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private static void TryWrite(string path, string content)
    {
        try
        {
            WriteFile(path, content);
        }
        catch
        {
            // Best effort: IO error exit code will be returned by caller.
        }
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  Compacty.Palletization.Host <request.json> <response.json> [--pretty] [--optimizer <spec>] [--generator ep|ems]");
        Console.Error.WriteLine("  Compacty.Palletization.Host <request.json> <response.json> --layout <layout.json> [--pretty]");
        Console.Error.WriteLine("  Compacty.Palletization.Host --stdio [--pretty] [--optimizer <spec>] [--generator ep|ems] < request.json > response.json");
        Console.Error.WriteLine("  optimizer spec: surface-aware (default), beam[:N], greedy, layer");
        Console.Error.WriteLine("  generator spec: ems (empty maximal spaces, default), ep (extreme points)");
        Console.Error.WriteLine("  --layout evaluates manual placements/unplaced instead of running an optimizer");
    }
}
