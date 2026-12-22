namespace Compacty.Palletization.Domain;

public readonly record struct ItemId
{
    public string Value { get; }

    public ItemId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Item identifier must not be empty.", nameof(value));
        }

        Value = value;
    }

    public override string ToString() => Value;
}

public readonly record struct ItemTypeId
{
    public string Value { get; }

    public ItemTypeId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Item type identifier must not be empty.", nameof(value));
        }

        Value = value;
    }

    public override string ToString() => Value;
}

public readonly record struct PalletId
{
    public string Value { get; }

    public PalletId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Pallet identifier must not be empty.", nameof(value));
        }

        Value = value;
    }

    public override string ToString() => Value;
}
