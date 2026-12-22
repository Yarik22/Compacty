using System.Collections.ObjectModel;

namespace Compacty.Palletization.Domain;

/// <summary>Validated lookup of item types and item instances. Preserves input item order.</summary>
public sealed class ItemCatalog
{
    private readonly Dictionary<ItemId, Item> _items;
    private readonly Dictionary<ItemTypeId, ItemType> _types;

    public IReadOnlyList<ItemType> ItemTypes { get; }
    public IReadOnlyList<Item> Items { get; }

    public ItemCatalog(IEnumerable<ItemType> itemTypes, IEnumerable<Item> items)
    {
        ArgumentNullException.ThrowIfNull(itemTypes);
        ArgumentNullException.ThrowIfNull(items);

        var typeList = itemTypes.ToList();
        var itemList = items.ToList();

        _types = new Dictionary<ItemTypeId, ItemType>();
        foreach (var type in typeList)
        {
            if (type is null)
            {
                throw new ArgumentException("Item type must not be null.", nameof(itemTypes));
            }

            if (!_types.TryAdd(type.Id, type))
            {
                throw new ArgumentException($"Duplicate item type id '{type.Id}'.", nameof(itemTypes));
            }
        }

        _items = new Dictionary<ItemId, Item>();
        foreach (var item in itemList)
        {
            if (item is null)
            {
                throw new ArgumentException("Item must not be null.", nameof(items));
            }

            if (!_items.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"Duplicate item id '{item.Id}'.", nameof(items));
            }

            if (!_types.ContainsKey(item.TypeId))
            {
                throw new ArgumentException(
                    $"Item '{item.Id}' references unknown item type '{item.TypeId}'.",
                    nameof(items));
            }
        }

        ItemTypes = new ReadOnlyCollection<ItemType>(typeList);
        Items = new ReadOnlyCollection<Item>(itemList);
    }

    public Item GetItem(ItemId id) =>
        _items.TryGetValue(id, out var item)
            ? item
            : throw new KeyNotFoundException($"Unknown item '{id}'.");

    public bool TryGetItem(ItemId id, out Item? item) => _items.TryGetValue(id, out item);

    public ItemType GetType(ItemTypeId id) =>
        _types.TryGetValue(id, out var type)
            ? type
            : throw new KeyNotFoundException($"Unknown item type '{id}'.");

    public bool TryGetType(ItemTypeId id, out ItemType? type) => _types.TryGetValue(id, out type);

    public Size3 GetSize(ItemId itemId) => GetType(GetItem(itemId).TypeId).Size;

    public OrientationSet GetAllowedOrientations(ItemId itemId)
    {
        var item = GetItem(itemId);
        return item.AllowedOrientationsOverride ?? GetType(item.TypeId).AllowedOrientations;
    }
}

public sealed class PalletizationProblem
{
    public IReadOnlyList<PalletSpec> Pallets { get; }
    public IReadOnlyList<ItemType> ItemTypes { get; }
    public IReadOnlyList<Item> Items { get; }
    public PalletizationSettings Settings { get; }
    public ItemCatalog Catalog { get; }

    public PalletizationProblem(
        IEnumerable<PalletSpec> pallets,
        IEnumerable<ItemType> itemTypes,
        IEnumerable<Item> items,
        PalletizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(pallets);
        ArgumentNullException.ThrowIfNull(itemTypes);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(settings);

        var palletList = pallets.ToList();
        if (palletList.Count == 0)
        {
            throw new ArgumentException("At least one pallet is required.", nameof(pallets));
        }

        var palletIds = new HashSet<PalletId>();
        foreach (var pallet in palletList)
        {
            if (pallet is null)
            {
                throw new ArgumentException("Pallet must not be null.", nameof(pallets));
            }

            if (!palletIds.Add(pallet.Id))
            {
                throw new ArgumentException($"Duplicate pallet id '{pallet.Id}'.", nameof(pallets));
            }
        }

        var catalog = new ItemCatalog(itemTypes, items);

        Pallets = new ReadOnlyCollection<PalletSpec>(palletList);
        ItemTypes = catalog.ItemTypes;
        Items = catalog.Items;
        Settings = settings;
        Catalog = catalog;
    }
}
