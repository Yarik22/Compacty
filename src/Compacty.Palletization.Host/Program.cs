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

            var pretty = args.Any(a => string.Equals(a, "--pretty", StringComparison.OrdinalIgnoreCase));
            var stdio = args.Any(a => string.Equals(a, "--stdio", StringComparison.OrdinalIgnoreCase));
            var positional = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();

            if (stdio)
            {
                var stdioRequestJson = Console.In.ReadToEnd();
                var stdioResponseJson = HostContract.SolveToJson(stdioRequestJson, pretty);
                Console.Out.Write(stdioResponseJson);
                return ExitOk;
            }

            if (positional.Length < 1 || positional.Length > 2)
            {
                PrintUsage();
                return ExitUsage;
            }

            var requestPath = positional[0];
            var responsePath = positional.Length == 2 ? positional[1] : null;

            string requestJson;
            try
            {
                requestJson = File.ReadAllText(requestPath, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                var err = HostContract.ProtocolErrorJson(HostContract.ErrorInvalidRequest, $"Cannot read request file '{requestPath}': {ex.Message}", pretty);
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

            var response = HostContract.SolveToJson(requestJson, pretty);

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
        Console.Error.WriteLine("  Compacty.Palletization.Host <request.json> <response.json> [--pretty]");
        Console.Error.WriteLine("  Compacty.Palletization.Host --stdio [--pretty] < request.json > response.json");
    }
}
