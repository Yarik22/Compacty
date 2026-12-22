using System.Collections.ObjectModel;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

public enum UnplacedReasonCode
{
    NoAdmissiblePosition = 0,
    NoAllowedOrientations = 1,
}

public sealed record UnplacedItem(
    ItemId ItemId,
    UnplacedReasonCode Code,
    string Message,
    IReadOnlyDictionary<string, int> RejectionCounts);

public sealed record OptimizationDiagnostics(
    int CandidatesEvaluated,
    int CandidatesAccepted,
    long ItemsProcessed);

public sealed class PlacementSolution
{
    public IReadOnlyList<Placement> Placements { get; }
    public IReadOnlyList<UnplacedItem> Unplaced { get; }
    public OptimizationDiagnostics Diagnostics { get; }

    public PlacementSolution(
        IEnumerable<Placement> placements,
        IEnumerable<UnplacedItem> unplaced,
        OptimizationDiagnostics diagnostics)
    {
        var placementList = placements?.ToList() ?? throw new ArgumentNullException(nameof(placements));
        var unplacedList = unplaced?.ToList() ?? throw new ArgumentNullException(nameof(unplaced));
        Placements = new ReadOnlyCollection<Placement>(placementList);
        Unplaced = new ReadOnlyCollection<UnplacedItem>(unplacedList);
        Diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
    }
}

public interface IPlacementOptimizer
{
    string Id { get; }

    PlacementSolution Optimize(PalletizationProblem problem, RuleSet rules, CancellationToken cancellationToken = default);
}
