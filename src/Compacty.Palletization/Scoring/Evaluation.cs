using System.Text;
using Compacty.Palletization.Analysis;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Scoring;

public static class GateNames
{
    public const string Perimeter = "Perimeter";
    public const string TopDeviation = "TopDeviation";
}

public sealed record GateViolation(
    PalletId PalletId,
    string Gate,
    Ratio Actual,
    Ratio Limit,
    string Message);

/// <summary>Full evaluation of one valid or invalid layout against gates and the decision hierarchy.</summary>
public sealed class SolutionEvaluation
{
    public bool HardConstraintsValid { get; }
    public bool WithinToleranceGates { get; }
    public IReadOnlyList<Violation> Violations { get; }
    public IReadOnlyList<GateViolation> GateViolations { get; }
    public LayoutMeasurements Measurements { get; }
    public AggregateMetrics Aggregate => Measurements.Aggregate;
    public IReadOnlyList<PalletMetrics> PalletMetrics => Measurements.Pallets;
    public int PlacedCount { get; }
    public int TotalItemCount { get; }
    public PalletizationStatus Status { get; }
    public string TieBreakKey { get; }

    public SolutionEvaluation(
        bool hardConstraintsValid,
        bool withinToleranceGates,
        IEnumerable<Violation> violations,
        IEnumerable<GateViolation> gateViolations,
        LayoutMeasurements measurements,
        int placedCount,
        int totalItemCount,
        PalletizationStatus status,
        string tieBreakKey)
    {
        HardConstraintsValid = hardConstraintsValid;
        WithinToleranceGates = withinToleranceGates;
        Violations = violations.ToList().AsReadOnly();
        GateViolations = gateViolations.ToList().AsReadOnly();
        Measurements = measurements ?? throw new ArgumentNullException(nameof(measurements));
        PlacedCount = placedCount;
        TotalItemCount = totalItemCount;
        Status = status;
        TieBreakKey = tieBreakKey ?? throw new ArgumentNullException(nameof(tieBreakKey));
    }
}

public sealed class EvaluationPolicy
{
    public SolutionEvaluation Evaluate(
        FinalLayout layout,
        ValidationResult validation,
        LayoutMeasurements measurements,
        PalletizationProblem problem)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(validation);
        ArgumentNullException.ThrowIfNull(measurements);
        ArgumentNullException.ThrowIfNull(problem);

        var gates = problem.Settings.Gates;
        var gateViolations = new List<GateViolation>();

        foreach (var palletMetrics in measurements.Pallets)
        {
            if (!palletMetrics.IsUsed)
            {
                continue;
            }

            var palletId = palletMetrics.Pallet.Id;

            if (gates.PerimeterMax is { } perimeterMax && palletMetrics.Perimeter is { } perimeter)
            {
                var actual = perimeter.Worst;
                if (actual > perimeterMax)
                {
                    gateViolations.Add(new GateViolation(
                        palletId,
                        GateNames.Perimeter,
                        actual,
                        perimeterMax,
                        $"Pallet '{palletId}': Perimeter Deviation {actual} exceeds gate {perimeterMax}."));
                }
            }

            if (gates.TopDeviationMax is { } topMax && palletMetrics.TopSurface is { } top)
            {
                var actual = top.Deviation;
                if (actual > topMax)
                {
                    gateViolations.Add(new GateViolation(
                        palletId,
                        GateNames.TopDeviation,
                        actual,
                        topMax,
                        $"Pallet '{palletId}': Top Surface Deviation {actual} exceeds gate {topMax}."));
                }
            }
        }

        var withinGates = gateViolations.Count == 0;
        var placed = layout.PlacedCount;
        var total = problem.Items.Count;
        var status = DeriveStatus(placed, total, withinGates);
        var tieKey = BuildTieBreakKey(layout);

        return new SolutionEvaluation(
            validation.IsValid,
            withinGates,
            validation.Violations,
            gateViolations,
            measurements,
            placed,
            total,
            status,
            tieKey);
    }

    public static PalletizationStatus DeriveStatus(int placedCount, int totalItemCount, bool withinToleranceGates)
    {
        var allPlaced = placedCount == totalItemCount;
        if (withinToleranceGates)
        {
            return allPlaced ? PalletizationStatus.Solved : PalletizationStatus.PartiallyPlaced;
        }

        return allPlaced
            ? PalletizationStatus.SolvedBelowTolerance
            : PalletizationStatus.PartiallyPlacedBelowTolerance;
    }

    public static string BuildTieBreakKey(FinalLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var builder = new StringBuilder();

        static void AppendString(StringBuilder sb, string value)
        {
            sb.Append(value.Length).Append(':').Append(value).Append(';');
        }

        foreach (var palletLayout in layout.Pallets)
        {
            builder.Append('P');
            AppendString(builder, palletLayout.Pallet.Id.Value);

            var placements = palletLayout.Placements
                .OrderBy(p => p.ItemId.Value, StringComparer.Ordinal)
                .ThenBy(p => (int)p.Orientation)
                .ThenBy(p => p.Origin.X)
                .ThenBy(p => p.Origin.Y)
                .ThenBy(p => p.Origin.Z);

            builder.Append('[');
            foreach (var placement in placements)
            {
                builder.Append('I');
                AppendString(builder, placement.ItemId.Value);
                builder.Append((int)placement.Orientation).Append(',')
                    .Append(placement.Origin.X).Append(',')
                    .Append(placement.Origin.Y).Append(',')
                    .Append(placement.Origin.Z).Append(';');
            }

            builder.Append(']');
        }

        builder.Append('U');
        foreach (var itemId in layout.Unplaced.OrderBy(id => id.Value, StringComparer.Ordinal))
        {
            AppendString(builder, itemId.Value);
        }

        return builder.ToString();
    }
}

/// <summary>
/// Lexicographic comparison by the agreed hierarchy:
/// hard constraints -> placed count -> gates -> imbalance -> worst Free Space -> deterministic tie-break.
/// When both layouts fail gates, the best one is chosen by
/// worst Perimeter -> worst TopDeviation -> imbalance -> worst Free Space -> tie-break.
/// </summary>
public sealed class SolutionComparer : IComparer<SolutionEvaluation>
{
    public static SolutionComparer Instance { get; } = new();

    public int Compare(SolutionEvaluation? x, SolutionEvaluation? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return 1;
        }

        if (y is null)
        {
            return -1;
        }

        // 1. Hard constraints: valid before invalid.
        var result = y.HardConstraintsValid.CompareTo(x.HardConstraintsValid);
        if (result != 0) return result;

        // 2. More placed items first.
        result = y.PlacedCount.CompareTo(x.PlacedCount);
        if (result != 0) return result;

        // 3. Passing gates first.
        result = y.WithinToleranceGates.CompareTo(x.WithinToleranceGates);
        if (result != 0) return result;

        if (x.WithinToleranceGates)
        {
            // 4. Lower imbalance, 5. lower worst Free Space.
            result = CompareRatios(x.Aggregate.Imbalance, y.Aggregate.Imbalance);
            if (result != 0) return result;

            result = CompareRatios(x.Aggregate.WorstFreeSpace, y.Aggregate.WorstFreeSpace);
            if (result != 0) return result;
        }
        else
        {
            // Best layout below tolerance: worst Perimeter -> worst Top -> imbalance -> worst Free Space.
            result = CompareRatios(x.Aggregate.WorstPerimeter, y.Aggregate.WorstPerimeter);
            if (result != 0) return result;

            result = CompareRatios(x.Aggregate.WorstTopDeviation, y.Aggregate.WorstTopDeviation);
            if (result != 0) return result;

            result = CompareRatios(x.Aggregate.Imbalance, y.Aggregate.Imbalance);
            if (result != 0) return result;

            result = CompareRatios(x.Aggregate.WorstFreeSpace, y.Aggregate.WorstFreeSpace);
            if (result != 0) return result;
        }

        // 6. Deterministic tie-break.
        return string.CompareOrdinal(x.TieBreakKey, y.TieBreakKey);
    }

    private static int CompareRatios(Ratio? left, Ratio? right)
    {
        var l = left ?? Ratio.Zero;
        var r = right ?? Ratio.Zero;
        return l.CompareTo(r);
    }
}
