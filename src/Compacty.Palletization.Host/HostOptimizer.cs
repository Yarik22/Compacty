using System.Globalization;
using Compacty.Palletization.Optimization;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    public const string DefaultOptimizerSpec = "beam:4";

    /// <summary>
    /// Parses a CLI optimizer selector: <c>beam</c>, <c>beam:N</c>, <c>beam-search[:N]</c>,
    /// <c>greedy</c>/<c>greedy-extreme-points</c>, or <c>layer</c>/<c>layer-based</c>.
    /// Null or blank selects the default Beam Search width.
    /// </summary>
    public static bool TryCreateOptimizer(
        string? spec,
        out IPlacementOptimizer? optimizer,
        out string error)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            optimizer = new BeamSearchOptimizer();
            error = string.Empty;
            return true;
        }

        var trimmed = spec.Trim();
        var colon = trimmed.IndexOf(':');
        var name = (colon < 0 ? trimmed : trimmed[..colon]).ToLowerInvariant();
        var value = colon < 0 ? null : trimmed[(colon + 1)..];

        switch (name)
        {
            case "beam":
            case "beam-search":
                if (value is null)
                {
                    optimizer = new BeamSearchOptimizer();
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

                optimizer = new BeamSearchOptimizer(width);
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

                optimizer = new GreedyExtremePointsOptimizer();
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

                optimizer = new LayerBasedOptimizer();
                error = string.Empty;
                return true;

            default:
                optimizer = null;
                error = $"Unknown optimizer '{trimmed}'. Expected beam[:N], greedy, or layer.";
                return false;
        }
    }
}
