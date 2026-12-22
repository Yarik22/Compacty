using Compacty.Palletization.Domain;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Api;

public static class InputErrorCodes
{
    public const string NullRequest = "NullRequest";
    public const string MissingItemTypes = "MissingItemTypes";
    public const string MissingItems = "MissingItems";
    public const string MissingSettings = "MissingSettings";
    public const string EmptyPallets = "EmptyPallets";
    public const string NullPallet = "NullPallet";
    public const string InvalidPalletId = "InvalidPalletId";
    public const string DuplicatePalletId = "DuplicatePalletId";
    public const string NullItemType = "NullItemType";
    public const string InvalidItemTypeId = "InvalidItemTypeId";
    public const string DuplicateItemTypeId = "DuplicateItemTypeId";
    public const string NullItem = "NullItem";
    public const string InvalidItemId = "InvalidItemId";
    public const string DuplicateItemId = "DuplicateItemId";
    public const string UnknownItemType = "UnknownItemType";
    public const string InvalidModel = "InvalidModel";
}

public sealed record InputError(string Code, string Message);

/// <summary>Public request to the palletization engine.</summary>
public sealed class PalletizationRequest
{
    /// <summary>Item type definitions. Must not be null and must have unique ids.</summary>
    public IReadOnlyList<ItemType> ItemTypes { get; }

    /// <summary>Item instances in the fixed processing sequence.</summary>
    public IReadOnlyList<Item> Items { get; }

    public PalletizationSettings Settings { get; }

    /// <summary>Pallets to use. Null means a single default pallet (1200 x 800 x 1800 mm).</summary>
    public IReadOnlyList<PalletSpec>? Pallets { get; }

    /// <summary>Rules to apply. Null means <see cref="RuleSet.Default"/>.</summary>
    public RuleSet? Rules { get; }

    public PalletizationRequest(
        IReadOnlyList<ItemType> itemTypes,
        IReadOnlyList<Item> items,
        PalletizationSettings settings,
        IReadOnlyList<PalletSpec>? pallets = null,
        RuleSet? rules = null)
    {
        ItemTypes = itemTypes;
        Items = items;
        Settings = settings;
        Pallets = pallets;
        Rules = rules;
    }
}
