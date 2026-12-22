using Compacty.Palletization.Analysis;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Optimization;
using Compacty.Palletization.Picking;
using Compacty.Palletization.Rules;
using Compacty.Palletization.Scoring;
using Compacty.Palletization.Validation;

namespace Compacty.Palletization.Api;

/// <summary>
/// Public entry point of the palletization engine: validates the request, runs the optimizer,
/// builds the final layout with informational notes, validates it independently, measures and
/// evaluates it, and builds the picking plan.
/// </summary>
public sealed class PalletizationEngine
{
    private readonly IPlacementOptimizer _optimizer;
    private readonly LayoutValidator _validator = new();
    private readonly LayoutAnalyzer _analyzer = new();
    private readonly EvaluationPolicy _policy = new();
    private readonly PickingPlanner _pickingPlanner = new();

    public PalletizationEngine(IPlacementOptimizer? optimizer = null)
    {
        _optimizer = optimizer ?? new BeamSearchOptimizer();
    }

    public PalletizationResult Solve(
        PalletizationRequest? request,
        CancellationToken cancellationToken = default)
    {
        var errors = ValidateRequest(request, out var problem, out var rules);
        if (errors.Count > 0 || problem is null || rules is null)
        {
            return PalletizationResult.Invalid(errors);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var solution = _optimizer.Optimize(problem, rules, cancellationToken);

            var placementsByPallet = solution.Placements
                .GroupBy(p => p.PalletId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Placement>)g.ToList());

            var palletLayouts = new List<PalletLayout>(problem.Pallets.Count);
            foreach (var pallet in problem.Pallets)
            {
                var placements = placementsByPallet.TryGetValue(pallet.Id, out var list)
                    ? list
                    : Array.Empty<Placement>();
                palletLayouts.Add(new PalletLayout(pallet, placements));
            }

            var unplacedIds = solution.Unplaced.Select(u => u.ItemId).ToList();
            var baseLayout = new FinalLayout(palletLayouts, unplacedIds);

            var context = new RuleContext(problem);
            var notes = new List<InformationalNote>();
            foreach (var noteRule in rules.NoteRules)
            {
                notes.AddRange(noteRule.Generate(baseLayout, context));
            }

            var finalLayout = notes.Count == 0
                ? baseLayout
                : new FinalLayout(palletLayouts, unplacedIds, notes);

            var validation = _validator.Validate(finalLayout, problem, rules);
            var measurements = _analyzer.Analyze(finalLayout, problem);
            var evaluation = _policy.Evaluate(finalLayout, validation, measurements, problem);
            var pickingPlan = _pickingPlanner.Build(finalLayout, problem);

            return new PalletizationResult(
                evaluation.Status,
                finalLayout,
                evaluation,
                pickingPlan,
                solution.Unplaced,
                null,
                solution.Diagnostics);
        }
        catch (OperationCanceledException)
        {
            return PalletizationResult.Cancelled();
        }
    }

    /// <summary>
    /// Evaluates a caller-supplied layout without running an optimizer. Uses the same independent
    /// validator, analyzer, evaluation policy, note rules and picking planner as <see cref="Solve"/>.
    /// Useful for manual placement UIs and external tools.
    /// </summary>
    public PalletizationResult EvaluateLayout(
        PalletizationRequest? request,
        IEnumerable<Placement>? placements,
        IEnumerable<ItemId>? unplaced,
        CancellationToken cancellationToken = default)
    {
        var errors = ValidateRequest(request, out var problem, out var rules);
        if (errors.Count > 0 || problem is null || rules is null)
        {
            return PalletizationResult.Invalid(errors);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return PalletizationResult.Cancelled();
        }

        var placementList = placements?.ToList() ?? throw new ArgumentNullException(nameof(placements));
        if (placementList.Any(p => p is null))
        {
            throw new ArgumentException("Placement must not be null.", nameof(placements));
        }

        var unplacedIds = unplaced?.ToList() ?? throw new ArgumentNullException(nameof(unplaced));
        var placementsByPallet = problem.Pallets.ToDictionary(p => p.Id, _ => new List<Placement>());
        foreach (var placement in placementList)
        {
            if (!placementsByPallet.TryGetValue(placement.PalletId, out var list))
            {
                throw new ArgumentException(
                    $"Placement of item '{placement.ItemId}' references unknown pallet '{placement.PalletId}'.",
                    nameof(placements));
            }

            list.Add(placement);
        }

        var palletLayouts = new List<PalletLayout>(problem.Pallets.Count);
        foreach (var pallet in problem.Pallets)
        {
            palletLayouts.Add(new PalletLayout(pallet, placementsByPallet[pallet.Id]));
        }

        var baseLayout = new FinalLayout(palletLayouts, unplacedIds);
        var context = new RuleContext(problem);
        var notes = new List<InformationalNote>();
        foreach (var noteRule in rules.NoteRules)
        {
            notes.AddRange(noteRule.Generate(baseLayout, context));
        }

        var finalLayout = notes.Count == 0
            ? baseLayout
            : new FinalLayout(palletLayouts, unplacedIds, notes);

        var validation = _validator.Validate(finalLayout, problem, rules);
        var measurements = _analyzer.Analyze(finalLayout, problem);
        var evaluation = _policy.Evaluate(finalLayout, validation, measurements, problem);
        var pickingPlan = _pickingPlanner.Build(finalLayout, problem);
        var unplacedItems = new List<UnplacedItem>(unplacedIds.Count);
        foreach (var itemId in unplacedIds)
        {
            unplacedItems.Add(new UnplacedItem(
                itemId,
                UnplacedReasonCode.NoAdmissiblePosition,
                $"Item '{itemId}' is not placed in the layout.",
                new Dictionary<string, int>(StringComparer.Ordinal)));
        }

        return new PalletizationResult(
            evaluation.Status,
            finalLayout,
            evaluation,
            pickingPlan,
            unplacedItems,
            null,
            null);
    }

    private static List<InputError> ValidateRequest(
        PalletizationRequest? request,
        out PalletizationProblem? problem,
        out RuleSet? rules)
    {
        problem = null;
        rules = null;
        var errors = new List<InputError>();

        if (request is null)
        {
            errors.Add(new InputError(InputErrorCodes.NullRequest, "Request must not be null."));
            return errors;
        }

        if (request.ItemTypes is null)
        {
            errors.Add(new InputError(InputErrorCodes.MissingItemTypes, "Item types list must not be null."));
        }

        if (request.Items is null)
        {
            errors.Add(new InputError(InputErrorCodes.MissingItems, "Items list must not be null."));
        }

        if (request.Settings is null)
        {
            errors.Add(new InputError(InputErrorCodes.MissingSettings, "Settings must not be null."));
        }

        var pallets = new List<PalletSpec>();
        if (request.Pallets is null)
        {
            pallets.Add(PalletSpec.Default());
        }
        else
        {
            foreach (var pallet in request.Pallets)
            {
                if (pallet is null)
                {
                    errors.Add(new InputError(InputErrorCodes.NullPallet, "Pallet must not be null."));
                    continue;
                }

                pallets.Add(pallet);
            }

            if (request.Pallets.Count == 0)
            {
                errors.Add(new InputError(InputErrorCodes.EmptyPallets, "At least one pallet is required."));
            }
        }

        var palletIds = new HashSet<PalletId>();
        foreach (var pallet in pallets)
        {
            if (string.IsNullOrWhiteSpace(pallet.Id.Value))
            {
                errors.Add(new InputError(InputErrorCodes.InvalidPalletId, "Pallet identifier must not be empty."));
                continue;
            }

            if (!palletIds.Add(pallet.Id))
            {
                errors.Add(new InputError(
                    InputErrorCodes.DuplicatePalletId,
                    $"Duplicate pallet id '{pallet.Id}'."));
            }
        }

        var typeIds = new HashSet<ItemTypeId>();
        if (request.ItemTypes is not null)
        {
            foreach (var type in request.ItemTypes)
            {
                if (type is null)
                {
                    errors.Add(new InputError(InputErrorCodes.NullItemType, "Item type must not be null."));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(type.Id.Value))
                {
                    errors.Add(new InputError(InputErrorCodes.InvalidItemTypeId, "Item type identifier must not be empty."));
                    continue;
                }

                if (!typeIds.Add(type.Id))
                {
                    errors.Add(new InputError(
                        InputErrorCodes.DuplicateItemTypeId,
                        $"Duplicate item type id '{type.Id}'."));
                }
            }
        }

        if (request.Items is not null)
        {
            var itemIds = new HashSet<ItemId>();
            foreach (var item in request.Items)
            {
                if (item is null)
                {
                    errors.Add(new InputError(InputErrorCodes.NullItem, "Item must not be null."));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(item.Id.Value))
                {
                    errors.Add(new InputError(InputErrorCodes.InvalidItemId, "Item identifier must not be empty."));
                    continue;
                }

                if (!itemIds.Add(item.Id))
                {
                    errors.Add(new InputError(
                        InputErrorCodes.DuplicateItemId,
                        $"Duplicate item id '{item.Id}'."));
                }

                if (!typeIds.Contains(item.TypeId))
                {
                    errors.Add(new InputError(
                        InputErrorCodes.UnknownItemType,
                        $"Item '{item.Id}' references unknown item type '{item.TypeId}'."));
                }
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        try
        {
            problem = new PalletizationProblem(
                pallets,
                request.ItemTypes!,
                request.Items!,
                request.Settings!);
        }
        catch (ArgumentException ex)
        {
            errors.Add(new InputError(InputErrorCodes.InvalidModel, ex.Message));
            return errors;
        }
        catch (OverflowException ex)
        {
            errors.Add(new InputError(InputErrorCodes.InvalidModel, ex.Message));
            return errors;
        }

        rules = request.Rules ?? RuleSet.Default;
        return errors;
    }
}
