using System.Collections.ObjectModel;

namespace Compacty.Palletization.Domain;

public sealed class ItemType
{
    public ItemTypeId Id { get; }
    public Size3 Size { get; }
    public OrientationSet AllowedOrientations { get; }

    /// <summary>
    /// True when the caller supplied an explicit orientation list rather than relying on the
    /// default "all orientations" for manual placement. Auto-palletization restricts the implicit
    /// default to upright WDH/DWH without changing manual validation.
    /// </summary>
    public bool AllowedOrientationsExplicit { get; }

    public IReadOnlySet<string> Tags { get; }
    public IReadOnlyDictionary<string, string> Properties { get; }

    public ItemType(
        ItemTypeId id,
        Size3 size,
        OrientationSet allowedOrientations,
        IEnumerable<string>? tags = null,
        IReadOnlyDictionary<string, string>? properties = null,
        bool allowedOrientationsExplicit = true)
    {
        if (string.IsNullOrWhiteSpace(id.Value))
        {
            throw new ArgumentException("Item type identifier must not be empty.", nameof(id));
        }

        if (allowedOrientations.IsEmpty)
        {
            throw new ArgumentException("At least one allowed orientation is required.", nameof(allowedOrientations));
        }

        Id = id;
        Size = size;
        AllowedOrientations = allowedOrientations;
        AllowedOrientationsExplicit = allowedOrientationsExplicit;
        Tags = new HashSet<string>(tags ?? Array.Empty<string>(), StringComparer.Ordinal);
        Properties = new ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(properties ?? new Dictionary<string, string>(), StringComparer.Ordinal));
    }

    public bool HasTag(string tag) => Tags.Contains(tag);
}

public sealed class Item
{
    public ItemId Id { get; }
    public ItemTypeId TypeId { get; }
    public OrientationSet? AllowedOrientationsOverride { get; }
    public IReadOnlySet<string> ExtraTags { get; }

    public Item(
        ItemId id,
        ItemTypeId typeId,
        OrientationSet? allowedOrientationsOverride = null,
        IEnumerable<string>? extraTags = null)
    {
        if (string.IsNullOrWhiteSpace(id.Value))
        {
            throw new ArgumentException("Item identifier must not be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(typeId.Value))
        {
            throw new ArgumentException("Item type identifier must not be empty.", nameof(typeId));
        }

        if (allowedOrientationsOverride is { IsEmpty: true })
        {
            throw new ArgumentException("Orientation override must not be empty.", nameof(allowedOrientationsOverride));
        }

        Id = id;
        TypeId = typeId;
        AllowedOrientationsOverride = allowedOrientationsOverride;
        ExtraTags = new HashSet<string>(extraTags ?? Array.Empty<string>(), StringComparer.Ordinal);
    }
}
