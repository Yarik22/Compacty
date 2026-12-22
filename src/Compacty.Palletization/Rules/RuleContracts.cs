using System.Collections.ObjectModel;
using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;

namespace Compacty.Palletization.Rules;

public sealed record RuleResult(bool IsSatisfied, string? Code = null, string? Message = null)
{
    public static RuleResult Ok { get; } = new(true);

    public static RuleResult Fail(string code, string message) => new(false, code, message);
}

public sealed record PlacementProposal(ItemId ItemId, PalletId PalletId, Orientation Orientation, Vec3 Origin)
{
    public static PlacementProposal FromPlacement(Placement placement) =>
        new(placement.ItemId, placement.PalletId, placement.Orientation, placement.Origin);
}

public readonly record struct PlacedBox(ItemId ItemId, Box3 Box);

/// <summary>Read-only view of already fixed placements (partial during search, full during validation).</summary>
public interface ILayoutView
{
    IReadOnlyList<Placement> Placements { get; }

    IReadOnlyList<PlacedBox> GetPlacedBoxes(PalletId palletId);
}

public interface IRuleContext
{
    PalletizationProblem Problem { get; }
    PalletizationSettings Settings { get; }
    ItemCatalog Catalog { get; }
}

public sealed class RuleContext : IRuleContext
{
    public PalletizationProblem Problem { get; }
    public PalletizationSettings Settings => Problem.Settings;
    public ItemCatalog Catalog => Problem.Catalog;

    public RuleContext(PalletizationProblem problem)
    {
        Problem = problem ?? throw new ArgumentNullException(nameof(problem));
    }
}

public interface IPlacementRule
{
    string Id { get; }

    RuleResult Evaluate(PlacementProposal proposal, ILayoutView layout, IRuleContext context);
}

public interface IFinalLayoutRule
{
    string Id { get; }

    RuleResult Evaluate(FinalLayout layout, IRuleContext context);
}

public interface INoteRule
{
    string Id { get; }

    IEnumerable<InformationalNote> Generate(FinalLayout layout, IRuleContext context);
}

/// <summary>Simple immutable view over a collection of placements.</summary>
public sealed class LayoutView : ILayoutView
{
    private readonly Dictionary<PalletId, IReadOnlyList<PlacedBox>> _boxesByPallet;
    private readonly List<Placement> _placements;

    public IReadOnlyList<Placement> Placements => _placements;

    public LayoutView(IEnumerable<Placement> placements, ItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(catalog);

        _placements = placements.ToList();
        _boxesByPallet = new Dictionary<PalletId, IReadOnlyList<PlacedBox>>();
        foreach (var placement in _placements)
        {
            if (placement is null)
            {
                throw new ArgumentException("Placement must not be null.", nameof(placements));
            }

            var size = catalog.GetSize(placement.ItemId);
            var box = OrientationGeometry.Place(size, placement.Orientation, placement.Origin);
            if (!_boxesByPallet.TryGetValue(placement.PalletId, out var list))
            {
                list = new List<PlacedBox>();
                _boxesByPallet[placement.PalletId] = list;
            }

            ((List<PlacedBox>)list).Add(new PlacedBox(placement.ItemId, box));
        }
    }

    public static LayoutView FromLayout(FinalLayout layout, ItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return new LayoutView(layout.AllPlacements, catalog);
    }

    public IReadOnlyList<PlacedBox> GetPlacedBoxes(PalletId palletId) =>
        _boxesByPallet.TryGetValue(palletId, out var list) ? list : Array.Empty<PlacedBox>();
}

public sealed class RuleSet
{
    public IReadOnlyList<IPlacementRule> PlacementRules { get; }
    public IReadOnlyList<IFinalLayoutRule> FinalLayoutRules { get; }
    public IReadOnlyList<INoteRule> NoteRules { get; }

    public bool HasFinalLayoutRules => FinalLayoutRules.Count > 0;

    public RuleSet(
        IEnumerable<IPlacementRule>? placementRules = null,
        IEnumerable<IFinalLayoutRule>? finalLayoutRules = null,
        IEnumerable<INoteRule>? noteRules = null)
    {
        PlacementRules = CopyRules(placementRules);
        FinalLayoutRules = CopyRules(finalLayoutRules);
        NoteRules = CopyRules(noteRules);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in PlacementRules)
        {
            if (!ids.Add($"placement:{rule.Id}"))
            {
                throw new ArgumentException($"Duplicate placement rule id '{rule.Id}'.", nameof(placementRules));
            }
        }

        foreach (var rule in FinalLayoutRules)
        {
            if (!ids.Add($"final:{rule.Id}"))
            {
                throw new ArgumentException($"Duplicate final rule id '{rule.Id}'.", nameof(finalLayoutRules));
            }
        }

        foreach (var rule in NoteRules)
        {
            if (!ids.Add($"note:{rule.Id}"))
            {
                throw new ArgumentException($"Duplicate note rule id '{rule.Id}'.", nameof(noteRules));
            }
        }
    }

    /// <summary>
    /// Built-in rules: allowed orientations, support, nothing on top of food
    /// (<c>NoStackOnTaggedRule("food")</c>), no same-tag stacking of water packs
    /// (<c>NoStackOnSameTagRule("water")</c>), upright-only fragile items
    /// (<c>UprightTaggedOrientationRule("fragile")</c>), and the informational pad note rule.
    /// </summary>
    public static RuleSet Default { get; } = new(
        new IPlacementRule[]
        {
            new OrientationRule(),
            new SupportRule(),
            new NoStackOnTaggedRule("food"),
            new NoStackOnSameTagRule("water"),
            new UprightTaggedOrientationRule("fragile"),
        },
        Array.Empty<IFinalLayoutRule>(),
        new INoteRule[] { new PadNoteRule() });

    private static IReadOnlyList<T> CopyRules<T>(IEnumerable<T>? rules)
    {
        if (rules is null)
        {
            return Array.Empty<T>();
        }

        var copy = rules.ToList();
        if (copy.Any(r => r is null))
        {
            throw new ArgumentException("Rule must not be null.", nameof(rules));
        }

        return new ReadOnlyCollection<T>(copy);
    }
}
