using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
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
    public static string Solve(string requestJson, string optimizerSpec, string generatorSpec)
    {
        if (!HostContract.TryCreateOptimizer(optimizerSpec, generatorSpec, out var optimizer, out var error) ||
            optimizer is null)
        {
            return ErrorJson("InvalidRequest", error);
        }

        return HostContract.SolveToJson(requestJson, optimizer: optimizer);
    }

    [JSExport]
    public static string EvaluateLayout(string requestJson, string layoutJson) =>
        HostContract.EvaluateLayoutToJson(requestJson, layoutJson);

    private static string ErrorJson(string code, string message)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteBoolean("ok", false);
            writer.WriteStartObject("error");
            writer.WriteString("code", code);
            writer.WriteString("message", message);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}

internal static class WasmProgram
{
    public static void Main()
    {
        // The runtime is started from JavaScript via dotnet.create() and JSExport methods.
    }
}
