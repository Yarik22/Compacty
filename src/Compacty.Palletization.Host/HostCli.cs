namespace Compacty.Palletization.Host;

/// <summary>Parsed command-line options of the sidecar host.</summary>
public sealed record HostCliOptions(
    bool Pretty,
    bool Stdio,
    string? OptimizerSpec,
    string? GeneratorSpec,
    string? LayoutSpec,
    IReadOnlyList<string> Positionals);

public static class HostCli
{
    public static bool TryParse(string[] args, out HostCliOptions options, out string error)
    {
        ArgumentNullException.ThrowIfNull(args);

        var pretty = false;
        var stdio = false;
        string? optimizerSpec = null;
        string? generatorSpec = null;
        string? layoutSpec = null;
        var positionals = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--pretty", StringComparison.OrdinalIgnoreCase))
            {
                pretty = true;
            }
            else if (string.Equals(arg, "--stdio", StringComparison.OrdinalIgnoreCase))
            {
                stdio = true;
            }
            else if (string.Equals(arg, "--optimizer", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    options = null!;
                    error = "Missing value for --optimizer.";
                    return false;
                }

                optimizerSpec = args[++i];
            }
            else if (arg.StartsWith("--optimizer=", StringComparison.OrdinalIgnoreCase))
            {
                optimizerSpec = arg["--optimizer=".Length..];
            }
            else if (string.Equals(arg, "--generator", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    options = null!;
                    error = "Missing value for --generator.";
                    return false;
                }

                generatorSpec = args[++i];
            }
            else if (arg.StartsWith("--generator=", StringComparison.OrdinalIgnoreCase))
            {
                generatorSpec = arg["--generator=".Length..];
            }
            else if (string.Equals(arg, "--layout", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    options = null!;
                    error = "Missing value for --layout.";
                    return false;
                }

                layoutSpec = args[++i];
            }
            else if (arg.StartsWith("--layout=", StringComparison.OrdinalIgnoreCase))
            {
                layoutSpec = arg["--layout=".Length..];
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                options = null!;
                error = $"Unknown option '{arg}'.";
                return false;
            }
            else
            {
                positionals.Add(arg);
            }
        }

        options = new HostCliOptions(pretty, stdio, optimizerSpec, generatorSpec, layoutSpec, positionals.AsReadOnly());
        error = string.Empty;
        return true;
    }
}
