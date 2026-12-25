using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Optimization;

/// <summary>
/// Orientation policy for automatic palletization (ADR/spec auto-layout-quality):
/// use an explicit item/type orientation list when the request supplied one; otherwise restrict
/// automatic placement to the natural upright orientations WDH/DWH. Manual validation keeps using
/// <see cref="ItemCatalog.GetAllowedOrientations"/> and is not changed.
/// </summary>
internal static class AutoOrientationPolicy
{
    public static OrientationSet GetAllowedOrientations(ItemCatalog catalog, ItemId itemId)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var item = catalog.GetItem(itemId);
        if (item.AllowedOrientationsOverride is { } itemOrientations)
        {
            return itemOrientations;
        }

        var type = catalog.GetType(item.TypeId);
        return type.AllowedOrientationsExplicit
            ? type.AllowedOrientations
            : OrientationSet.Upright;
    }
}
