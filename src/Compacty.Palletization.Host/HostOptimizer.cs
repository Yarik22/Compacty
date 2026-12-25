using System.Globalization;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    public const string DefaultOptimizerSpec = "surface-aware";

    /// <summary>
    /// Parses a CLI optimizer selector: <c>surface</c>/<c>surface-aware</c>,
    /// <c>beam</c>, <c>beam:N</c>, <c>beam-search[:N]</c>,
    /// <c>greedy</c>/<c>greedy-extreme-points</c>, or <c>layer</c>/<c>layer-based</c>.
    /// Null or blank selects <see cref="SurfaceAwareOptimizer"/>.
    /// </summary>
    public static bool TryCreateOptimizer(
        string? spec,
        out IPlacementOptimizer? optimizer,
        out string error) =>
        TryCreateOptimizer(spec, generatorSpec: null, out optimizer, out error);

    /// <summary>
    /// Parses optimizer and candidate-generator selectors. Generator spec: <c>ems</c> /
    /// <c>empty-maximal-spaces</c> (default) or <c>ep</c> / <c>extreme-points</c>.
    /// </summary>
    public static bool TryCreateOptimizer(
        string? spec,
        string? generatorSpec,
        out IPlacementOptimizer? optimizer,
        out string error)
    {
        if (!TryCreateCandidateGenerator(generatorSpec, out var generator, out error))
        {
            optimizer = null;
            return false;
        }

        if (string.IsNullOrWhiteSpace(spec))
        {
            optimizer = new SurfaceAwareOptimizer(candidateGenerator: generator);
            error = string.Empty;
            return true;
        }

        var trimmed = spec.Trim();
        var colon = trimmed.IndexOf(':');
        var name = (colon < 0 ? trimmed : trimmed[..colon]).ToLowerInvariant();
        var value = colon < 0 ? null : trimmed[(colon + 1)..];

        switch (name)
        {
            case "surface":
            case "surface-aware":
                if (value is not null)
                {
                    optimizer = null;
                    error = $"Optimizer '{name}' does not accept a parameter.";
                    return false;
                }

                optimizer = new SurfaceAwareOptimizer(candidateGenerator: generator);
                error = string.Empty;
                return true;

            case "beam":
            case "beam-search":
                if (value is null)
                {
                    optimizer = new BeamSearchOptimizer(candidateGenerator: generator);
                    error = string.Empty;
                    return true;
                }

                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var width) ||
                    width <= 0)
                {
                    optimizer = null;
                    error = $"Invalid beam width '{value}'. Expected a positive integer, for example beam:4.";
                    return false;
                }

                optimizer = new BeamSearchOptimizer(width, generator);
                error = string.Empty;
                return true;

            case "greedy":
            case "greedy-extreme-points":
                if (value is not null)
                {
                    optimizer = null;
                    error = $"Optimizer '{name}' does not accept a parameter.";
                    return false;
                }

                optimizer = new GreedyExtremePointsOptimizer(generator);
                error = string.Empty;
                return true;

            case "layer":
            case "layer-based":
                if (value is not null)
                {
                    optimizer = null;
                    error = $"Optimizer '{name}' does not accept a parameter.";
                    return false;
                }

                optimizer = new LayerBasedOptimizer(generator);
                error = string.Empty;
                return true;

            default:
                optimizer = null;
                error = $"Unknown optimizer '{trimmed}'. Expected surface-aware, beam[:N], greedy, or layer.";
                return false;
        }
    }

    /// <summary>
    /// Parses a CLI candidate-generator selector: <c>ems</c> (empty maximal spaces, default) or
    /// <c>ep</c> (extreme points). Null or blank selects the default EMS generator.
    /// </summary>
    public static bool TryCreateCandidateGenerator(
        string? spec,
        out ICandidateGenerator generator,
        out string error)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            generator = new EmptyMaximalSpaceCandidateGenerator();
            error = string.Empty;
            return true;
        }

        switch (spec.Trim().ToLowerInvariant())
        {
            case "ep":
            case "extreme-point":
            case "extreme-points":
                generator = new ExtremePointCandidateGenerator();
                error = string.Empty;
                return true;

            case "ems":
            case "empty-maximal-space":
            case "empty-maximal-spaces":
                generator = new EmptyMaximalSpaceCandidateGenerator();
                error = string.Empty;
                return true;

            default:
                generator = null!;
                error = $"Unknown candidate generator '{spec}'. Expected ep or ems.";
                return false;
        }
    }
}
