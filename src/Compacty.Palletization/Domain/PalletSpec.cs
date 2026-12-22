using System.Collections.ObjectModel;

namespace Compacty.Palletization.Domain;

public sealed class PalletSpec
{
    public const int DefaultWidth = 1200;
    public const int DefaultDepth = 800;
    public const int DefaultMaxHeight = 1800;

    public PalletId Id { get; }
    public int Width { get; }
    public int Depth { get; }
    public int MaxHeight { get; }
    public IReadOnlyDictionary<string, string> Extensions { get; }

    public long PalletVolume => (long)Width * Depth * MaxHeight;

    public long BaseArea => (long)Width * Depth;

    public PalletSpec(
        PalletId id,
        int width,
        int depth,
        int maxHeight,
        IReadOnlyDictionary<string, string>? extensions = null)
    {
        if (string.IsNullOrWhiteSpace(id.Value))
        {
            throw new ArgumentException("Pallet identifier must not be empty.", nameof(id));
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Pallet width must be positive.");
        }

        if (depth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(depth), "Pallet depth must be positive.");
        }

        if (maxHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxHeight), "Pallet max height must be positive.");
        }

        Id = id;
        Width = width;
        Depth = depth;
        MaxHeight = maxHeight;
        Extensions = new ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(extensions ?? new Dictionary<string, string>(), StringComparer.Ordinal));
    }

    /// <summary>Default pallet: 1200 x 800 x 1800 mm (EUR pallet footprint).</summary>
    public static PalletSpec Default(PalletId? id = null) =>
        new(id ?? new PalletId("pallet-1"), DefaultWidth, DefaultDepth, DefaultMaxHeight);

    public override string ToString() => $"{Id}: {Width}x{Depth}x{MaxHeight}";
}
