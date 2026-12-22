using System.Text;
using Compacty.Palletization.Host;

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

            if (!HostContract.TryCreateOptimizer(cli.OptimizerSpec, out var optimizer, out var optimizerError) ||
                optimizer is null)
            {
                Console.Error.WriteLine(optimizerError);
                PrintUsage();
                return ExitUsage;
            }

            if (cli.Stdio)
            {
                var stdioRequestJson = Console.In.ReadToEnd();
                string stdioResponseJson;
                if (cli.LayoutSpec is null)
                {
                    stdioResponseJson = HostContract.SolveToJson(stdioRequestJson, cli.Pretty, optimizer);
                }
                else
                {
                    string stdioLayoutJson;
                    try
                    {
                        stdioLayoutJson = File.ReadAllText(cli.LayoutSpec, Encoding.UTF8);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                    {
                        Console.Error.WriteLine($"Cannot read layout file '{cli.LayoutSpec}': {ex.Message}");
                        return ExitIoError;
                    }

                    stdioResponseJson = HostContract.EvaluateLayoutToJson(stdioRequestJson, stdioLayoutJson, cli.Pretty);
                }

                Console.Out.Write(stdioResponseJson);
                return ExitOk;
            }

            if (cli.Positionals.Count < 1 || cli.Positionals.Count > 2)
            {
                PrintUsage();
                return ExitUsage;
            }

            var requestPath = cli.Positionals[0];
            var responsePath = cli.Positionals.Count == 2 ? cli.Positionals[1] : null;

            string requestJson;
            try
            {
                requestJson = File.ReadAllText(requestPath, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                var err = HostContract.ProtocolErrorJson(HostContract.ErrorInvalidRequest, $"Cannot read request file '{requestPath}': {ex.Message}", cli.Pretty);
                if (responsePath is not null)
                {
                    TryWrite(responsePath, err);
                }
                else
                {
                    Console.Error.WriteLine(ex.Message);
                }

                return ExitIoError;
            }

            string? layoutJson = null;
            if (cli.LayoutSpec is not null)
            {
                try
                {
                    layoutJson = File.ReadAllText(cli.LayoutSpec, Encoding.UTF8);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    var err = HostContract.ProtocolErrorJson(
                        HostContract.ErrorInvalidRequest,
                        $"Cannot read layout file '{cli.LayoutSpec}': {ex.Message}",
                        cli.Pretty);
                    if (responsePath is not null)
                    {
                        TryWrite(responsePath, err);
                    }
                    else
                    {
                        Console.Error.WriteLine(ex.Message);
                    }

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
                var dir = Path.GetDirectoryName(Path.GetFullPath(responsePath));
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(responsePath, response, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                return ExitOk;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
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

    private static void TryWrite(string path, string content)
    {
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch
        {
            // Best effort: IO error exit code will be returned by caller.
        }
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  Compacty.Palletization.Host <request.json> <response.json> [--pretty] [--optimizer <spec>]");
        Console.Error.WriteLine("  Compacty.Palletization.Host <request.json> <response.json> --layout <layout.json> [--pretty]");
        Console.Error.WriteLine("  Compacty.Palletization.Host --stdio [--pretty] [--optimizer <spec>] < request.json > response.json");
        Console.Error.WriteLine("  optimizer spec: beam[:N] (default beam:4), greedy, layer");
        Console.Error.WriteLine("  --layout evaluates manual placements/unplaced instead of running an optimizer");
    }
}
