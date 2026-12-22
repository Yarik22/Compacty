using System.Collections.ObjectModel;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Picking;
using Compacty.Palletization.Scoring;

namespace Compacty.Palletization.Api;

public sealed class PalletizationResult
{
    public PalletizationStatus Status { get; }

    /// <summary>Full layout, including empty pallets. Null for InvalidInput and Cancelled.</summary>
    public FinalLayout? FinalLayout { get; }

    /// <summary>Full evaluation: violations, gate violations, metrics and status. Null for InvalidInput and Cancelled.</summary>
    public SolutionEvaluation? Evaluation { get; }

    /// <summary>Picking plan over placed items. Null for InvalidInput and Cancelled.</summary>
    public PickingPlan? PickingPlan { get; }

    /// <summary>Unplaced items with reasons and rejection counters, in input order.</summary>
    public IReadOnlyList<UnplacedItem> Unplaced { get; }

    /// <summary>Input errors for InvalidInput; otherwise empty.</summary>
    public IReadOnlyList<InputError> InputErrors { get; }

    /// <summary>Search diagnostics. Null for InvalidInput and Cancelled.</summary>
    public OptimizationDiagnostics? Diagnostics { get; }

    internal PalletizationResult(
        PalletizationStatus status,
        FinalLayout? finalLayout,
        SolutionEvaluation? evaluation,
        PickingPlan? pickingPlan,
        IEnumerable<UnplacedItem>? unplaced,
        IEnumerable<InputError>? inputErrors,
        OptimizationDiagnostics? diagnostics)
    {
        Status = status;
        FinalLayout = finalLayout;
        Evaluation = evaluation;
        PickingPlan = pickingPlan;
        Unplaced = new ReadOnlyCollection<UnplacedItem>((unplaced ?? Array.Empty<UnplacedItem>()).ToList());
        InputErrors = new ReadOnlyCollection<InputError>((inputErrors ?? Array.Empty<InputError>()).ToList());
        Diagnostics = diagnostics;
    }

    internal static PalletizationResult Invalid(IEnumerable<InputError> errors) =>
        new(
            PalletizationStatus.InvalidInput,
            null,
            null,
            null,
            null,
            errors,
            null);

    internal static PalletizationResult Cancelled() =>
        new(
            PalletizationStatus.Cancelled,
            null,
            null,
            null,
            null,
            null,
            null);
}
