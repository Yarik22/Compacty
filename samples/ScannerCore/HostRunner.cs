using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Compacty.Palletization.Scanner;

public sealed record HostCommand(string FileName, IReadOnlyList<string> PrefixArgs, string Description);

public static class HostRunner
{
    private const int HostTimeoutMs = 30_000;

    public static HostCommand ResolveHost(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var fullPath = PathLookup.ResolveExistingFile(explicitPath);
            if (fullPath is null)
            {
                throw new PrototypeException(1, $"Host not found: {explicitPath}");
            }

            return FromExistingPath(fullPath);
        }

        var exeName = OperatingSystem.IsWindows() ? "Compacty.Palletization.Host.exe" : "Compacty.Palletization.Host";
        const string dllName = "Compacty.Palletization.Host.dll";
        foreach (var root in CandidateRoots())
        {
            foreach (var configuration in new[] { "Debug", "Release" })
            {
                var binDir = Path.Combine(root, "src", "Compacty.Palletization.Host", "bin", configuration, "net11.0");
                var exePath = Path.Combine(binDir, exeName);
                if (File.Exists(exePath))
                {
                    return new HostCommand(exePath, [], exePath);
                }

                var dllPath = Path.Combine(binDir, dllName);
                if (File.Exists(dllPath))
                {
                    return new HostCommand("dotnet", [dllPath], dllPath);
                }
            }
        }

        throw new PrototypeException(
            1,
            "Compacty.Palletization.Host was not found. Build the solution (`dotnet build Compacty.slnx -c Debug`) or pass --host <path>.");
    }

    public static string Run(HostCommand host, string requestJson, string optimizerSpec, bool pretty)
    {
        return RunProcess(host, requestJson, optimizerSpec, null, pretty);
    }

    public static string RunLayout(HostCommand host, string requestJson, string layoutJson, bool pretty = false)
    {
        var layoutPath = Path.Combine(Path.GetTempPath(), $"compacty_layout_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(layoutPath, layoutJson, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return RunProcess(host, requestJson, null, layoutPath, pretty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new PrototypeException(1, $"Cannot prepare layout file: {ex.Message}");
        }
        finally
        {
            try
            {
                if (File.Exists(layoutPath))
                {
                    File.Delete(layoutPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best effort cleanup of temp file.
            }
        }
    }

    private static string RunProcess(
        HostCommand host,
        string requestJson,
        string? optimizerSpec,
        string? layoutPath,
        bool pretty)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = host.FileName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var prefixArg in host.PrefixArgs)
        {
            startInfo.ArgumentList.Add(prefixArg);
        }

        startInfo.ArgumentList.Add("--stdio");
        if (layoutPath is not null)
        {
            startInfo.ArgumentList.Add("--layout");
            startInfo.ArgumentList.Add(layoutPath);
        }
        else if (optimizerSpec is not null)
        {
            startInfo.ArgumentList.Add("--optimizer");
            startInfo.ArgumentList.Add(optimizerSpec);
        }
        if (pretty)
        {
            startInfo.ArgumentList.Add("--pretty");
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new PrototypeException(1, $"Failed to start host: {host.Description}");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            string? stdinError = null;
            try
            {
                process.StandardInput.Write(requestJson);
                process.StandardInput.Close();
            }
            catch (IOException ex)
            {
                stdinError = ex.Message;
            }

            if (!process.WaitForExit(HostTimeoutMs))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // Process already exited.
                }

                throw new PrototypeException(1, $"Host timed out after {HostTimeoutMs / 1000} s.");
            }

            process.WaitForExit();
            var stdout = stdoutTask.GetAwaiter().GetResult();
            var stderr = stderrTask.GetAwaiter().GetResult();
            if (process.ExitCode != 0)
            {
                var detail = stderr.Trim();
                if (detail.Length == 0)
                {
                    detail = stdinError ?? "no error output";
                }

                throw new PrototypeException(1, $"Host exited with code {process.ExitCode}: {detail}");
            }

            if (string.IsNullOrWhiteSpace(stdout))
            {
                throw new PrototypeException(1, $"Host returned an empty response. {stderr.Trim()}");
            }

            return stdout;
        }
        catch (PrototypeException)
        {
            throw;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            throw new PrototypeException(1, $"Cannot run host '{host.Description}': {ex.Message}");
        }
    }

    public static HostCommand FromExistingPath(string path)
    {
        if (path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            return new HostCommand("dotnet", [path], path);
        }

        return new HostCommand(path, [], path);
    }

    private static IEnumerable<string> CandidateRoots()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(Path.GetFullPath(start));
            for (var depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
            {
                if (seen.Add(directory.FullName))
                {
                    yield return directory.FullName;
                }
            }
        }
    }
}

public static class ResponseFormatter
{
    public static string Format(
        string responseJson,
        int scannedItems,
        int scannedTypes,
        IReadOnlyList<ScannedPalletLabel>? palletLabels = null)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(responseJson);
        }
        catch (JsonException ex)
        {
            throw new PrototypeException(1, $"Host returned invalid JSON: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new PrototypeException(1, "Host returned an unexpected JSON root.");
            }

            if (root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False)
            {
                throw new PrototypeException(1, $"Host error: {ReadHostError(root)}");
            }

            var builder = new StringBuilder();
            builder.AppendLine($"Scanned: {scannedItems} items, {scannedTypes} types");
            if (palletLabels is { Count: > 0 })
            {
                var labels = palletLabels.Select(label =>
                    label.PalletId is { Length: > 0 }
                        ? $"{label.Display} -> {label.PalletId} [{label.TypeId}]"
                        : $"{label.Display} [{label.TypeId}]");
                builder.AppendLine("Pallet labels: " + string.Join(", ", labels));
            }

            var status = TryGetString(root, "status");
            if (status.Length == 0)
            {
                status = "unknown";
            }

            var placed = 0;
            var total = scannedItems;
            if (root.TryGetProperty("evaluation", out var evaluation) && evaluation.ValueKind == JsonValueKind.Object)
            {
                placed = TryGetInt(evaluation, "placedCount", placed);
                total = TryGetInt(evaluation, "totalItemCount", total);
            }

            builder.AppendLine($"Status: {status} ({placed}/{total} placed)");

            if (root.TryGetProperty("finalLayout", out var layout) && layout.ValueKind == JsonValueKind.Object &&
                layout.TryGetProperty("pallets", out var pallets) && pallets.ValueKind == JsonValueKind.Array)
            {
                var counts = new List<string>();
                foreach (var pallet in pallets.EnumerateArray())
                {
                    if (pallet.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var palletId = "?";
                    if (pallet.TryGetProperty("pallet", out var palletInfo) && palletInfo.ValueKind == JsonValueKind.Object)
                    {
                        var id = TryGetString(palletInfo, "id");
                        if (id.Length > 0)
                        {
                            palletId = id;
                        }
                    }

                    var count = pallet.TryGetProperty("placements", out var placements) && placements.ValueKind == JsonValueKind.Array
                        ? placements.GetArrayLength()
                        : 0;
                    counts.Add($"{palletId}={count}");
                }

                builder.AppendLine("Pallets: " + (counts.Count > 0 ? string.Join(", ", counts) : "(none)"));
            }

            if (root.TryGetProperty("unplaced", out var unplaced) && unplaced.ValueKind == JsonValueKind.Array && unplaced.GetArrayLength() > 0)
            {
                builder.AppendLine($"Unplaced: {unplaced.GetArrayLength()}");
            }

            builder.AppendLine("Picking plan:");
            AppendPickingPlan(builder, root);
            return builder.ToString().TrimEnd();
        }
    }

    private static void AppendPickingPlan(StringBuilder builder, JsonElement root)
    {
        if (!root.TryGetProperty("pickingPlan", out var plan) || plan.ValueKind != JsonValueKind.Object ||
            !plan.TryGetProperty("chunks", out var chunks) || chunks.ValueKind != JsonValueKind.Array || chunks.GetArrayLength() == 0)
        {
            builder.AppendLine("  (none)");
            return;
        }

        var stepNumber = 0;
        foreach (var chunk in chunks.EnumerateArray())
        {
            if (chunk.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var number = TryGetInt(chunk, "number", 0);
            long volume = 0;
            if (chunk.TryGetProperty("totalVolumeMm3", out var volumeElement) && volumeElement.TryGetInt64(out var parsedVolume))
            {
                volume = parsedVolume;
            }

            builder.AppendLine($"  Chunk {number} (volume {volume} mm3):");
            if (!chunk.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var step in steps.EnumerateArray())
            {
                if (step.ValueKind != JsonValueKind.Object ||
                    !step.TryGetProperty("placement", out var placement) ||
                    placement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                stepNumber++;
                var itemId = TryGetString(placement, "itemId");
                var typeId = TryGetString(placement, "typeId");
                var palletId = TryGetString(placement, "palletId");
                var orientation = TryGetString(placement, "orientation");

                var x = 0;
                var y = 0;
                var z = 0;
                if (placement.TryGetProperty("origin", out var origin) && origin.ValueKind == JsonValueKind.Object)
                {
                    x = TryGetInt(origin, "x", 0);
                    y = TryGetInt(origin, "y", 0);
                    z = TryGetInt(origin, "z", 0);
                }

                var sizeText = "";
                if (placement.TryGetProperty("size", out var size) && size.ValueKind == JsonValueKind.Object)
                {
                    sizeText = $" size={TryGetInt(size, "width", 0)}x{TryGetInt(size, "depth", 0)}x{TryGetInt(size, "height", 0)}";
                }

                var notesText = "";
                if (step.TryGetProperty("notes", out var notes) && notes.ValueKind == JsonValueKind.Array && notes.GetArrayLength() > 0)
                {
                    var noteValues = notes.EnumerateArray()
                        .Where(note => note.ValueKind == JsonValueKind.String)
                        .Select(note => note.GetString())
                        .Where(note => !string.IsNullOrWhiteSpace(note));
                    var joinedNotes = string.Join("; ", noteValues);
                    if (joinedNotes.Length > 0)
                    {
                        notesText = $" notes={joinedNotes}";
                    }
                }

                builder.AppendLine(
                    $"    #{stepNumber} pallet={palletId} item={itemId} type={typeId} orientation={orientation} origin=({x},{y},{z}){sizeText}{notesText}");
            }
        }
    }

    private static string ReadHostError(JsonElement root)
    {
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            var code = TryGetString(error, "code");
            var message = TryGetString(error, "message");
            var parts = new[] { code, message }.Where(part => part.Length > 0);
            var joined = string.Join(": ", parts);
            if (joined.Length > 0)
            {
                return joined;
            }
        }

        return "unknown error";
    }

    private static string TryGetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
    }

    private static int TryGetInt(JsonElement element, string name, int fallback)
    {
        return element.TryGetProperty(name, out var value) && value.TryGetInt32(out var parsed)
            ? parsed
            : fallback;
    }
}
