using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Compacty.Palletization.Host;

[SupportedOSPlatform("browser")]
public static partial class CompactyWasm
{
    [JSExport]
    public static string Ping() => "pong";

    [JSExport]
    public static string SolveDefault(string requestJson) =>
        HostContract.SolveToJson(requestJson);

    [JSExport]
    public static string EvaluateLayout(string requestJson, string layoutJson) =>
        HostContract.EvaluateLayoutToJson(requestJson, layoutJson);
}

internal static class WasmProgram
{
    public static void Main()
    {
        // The runtime is started from JavaScript via dotnet.create() and JSExport methods.
    }
}
