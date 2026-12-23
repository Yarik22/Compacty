using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Compacty.Palletization.Host;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    WriteIndented = false)]
[JsonSerializable(typeof(SolveRequestDto))]
[JsonSerializable(typeof(ManualLayoutDto))]
[JsonSerializable(typeof(SolveResponseDto))]
internal partial class HostJsonContext : JsonSerializerContext;

internal static class HostJson
{
    private static readonly JsonWriterOptions CompactWriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonWriterOptions PrettyWriterOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static SolveRequestDto? DeserializeRequest(string json) =>
        JsonSerializer.Deserialize(json, HostJsonContext.Default.SolveRequestDto);

    public static ManualLayoutDto? DeserializeLayout(string json) =>
        JsonSerializer.Deserialize(json, HostJsonContext.Default.ManualLayoutDto);

    public static string SerializeResponse(SolveResponseDto response, bool indented = false) =>
        Serialize(response, HostJsonContext.Default.SolveResponseDto, indented);

    public static string SerializeRequest(SolveRequestDto request, bool indented = false) =>
        Serialize(request, HostJsonContext.Default.SolveRequestDto, indented);

    private static string Serialize<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo, bool indented)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, indented ? PrettyWriterOptions : CompactWriterOptions))
        {
            JsonSerializer.Serialize(writer, value, typeInfo);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
