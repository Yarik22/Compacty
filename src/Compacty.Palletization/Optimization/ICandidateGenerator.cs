using Compacty.Palletization.Domain;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Generates deterministic candidate origins for one oriented item on one pallet.
/// Candidate generation is geometric only: bounds, height, overlap, support, and custom rules are
/// checked by the optimizer after these origins are produced.
/// </summary>
public interface ICandidateGenerator
{
    /// <summary>
    /// Appends origins in a stable order: existing extreme points first, then wall anchors ordered
    /// by z, y, x. Wall anchors already present in <paramref name="extremePointSet"/> are omitted.
    /// The caller owns and may reuse <paramref name="destination"/>; this method does not clear it.
    /// </summary>
    void Generate(
        PalletSpec pallet,
        Size3 orientedSize,
        int overhangToleranceMm,
        IReadOnlyList<Vec3> extremePoints,
        IReadOnlySet<Vec3> extremePointSet,
        IReadOnlyCollection<int> zLevels,
        List<Vec3> destination);
}

/// <summary>
/// Optional extension of <see cref="ICandidateGenerator"/> that can also use the already placed
/// boxes. Generators that implement it can emit extra anchors aligned to the corners of box tops,
/// which improves cavity filling in mixed-size layouts.
/// </summary>
public interface IBoxAwareCandidateGenerator : ICandidateGenerator
{
    /// <summary>
    /// Appends the regular candidates first and then extra box-top anchors. Points already present
    /// in <paramref name="extremePointSet"/> are omitted; the method does not clear
    /// <paramref name="destination"/>.
    /// </summary>
    void Generate(
        PalletSpec pallet,
        Size3 orientedSize,
        int overhangToleranceMm,
        IReadOnlyList<Vec3> extremePoints,
        IReadOnlySet<Vec3> extremePointSet,
        IReadOnlyCollection<int> zLevels,
        IReadOnlyList<PlacedBox> placedBoxes,
        List<Vec3> destination);
}
