namespace Compacty.Palletization.Tests;

/// <summary>Placement rule that forbids placing tagged items above the pallet base.</summary>
internal sealed class FloorOnlyRule : IPlacementRule
{
    private readonly string _tag;

    public string Id => "floor-only";
    public int Evaluations { get; private set; }

    public FloorOnlyRule(string tag)
    {
        _tag = tag;
    }

    public RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context)
    {
        Evaluations++;
        var item = context.Catalog.GetItem(proposal.ItemId);
        var type = context.Catalog.GetType(item.TypeId);
        if (!item.ExtraTags.Contains(_tag) && !type.HasTag(_tag))
        {
            return RuleResult.Ok;
        }

        return proposal.Origin.Z == 0
            ? RuleResult.Ok
            : RuleResult.Fail("NotOnFloor", $"Item '{proposal.ItemId}' must be placed on the pallet floor.");
    }
}

internal sealed class RejectAllFinalRule : IFinalLayoutRule
{
    public string Id => "reject-all";

    public RuleResult Evaluate(FinalLayout layout, IRuleContext context) =>
        RuleResult.Fail("Rejected", "Final layout rejected by test rule.");
}

internal sealed class GeneralNoteRule : INoteRule
{
    public string Id => "general-note";

    public IEnumerable<InformationalNote> Generate(FinalLayout layout, IRuleContext context)
    {
        yield return new InformationalNote(NoteKind.General, "General note", null, null, Id);
    }
}

/// <summary>Optimizer stub that returns a fixed solution and records the arguments it received.</summary>
internal sealed class StubOptimizer : IPlacementOptimizer
{
    private readonly PlacementSolution _solution;

    public string Id => "stub";
    public PalletizationProblem? LastProblem { get; private set; }
    public RuleSet? LastRules { get; private set; }
    public CancellationToken LastToken { get; private set; }
    public int Calls { get; private set; }

    public StubOptimizer(PlacementSolution solution)
    {
        _solution = solution;
    }

    public PlacementSolution Optimize(
        PalletizationProblem problem,
        RuleSet rules,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        LastProblem = problem;
        LastRules = rules;
        LastToken = cancellationToken;
        return _solution;
    }
}

internal sealed class CancellingOptimizer : IPlacementOptimizer
{
    public string Id => "cancelling";

    public PlacementSolution Optimize(
        PalletizationProblem problem,
        RuleSet rules,
        CancellationToken cancellationToken = default) =>
        throw new OperationCanceledException("Cancelled by test optimizer.", cancellationToken);
}
