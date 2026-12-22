using System.Collections;

namespace Compacty.Palletization.Domain;

/// <summary>Immutable non-empty set of allowed space orientations.</summary>
public readonly struct OrientationSet : IEquatable<OrientationSet>, IEnumerable<Orientation>
{
    private readonly Orientation[]? _items;

    public static OrientationSet All { get; } = From(Enum.GetValues<Orientation>());

    /// <summary>Orientations that keep the original height on the Z axis.</summary>
    public static OrientationSet Upright { get; } = From(Orientation.WDH, Orientation.DWH);

    public OrientationSet(params Orientation[] orientations)
    {
        if (orientations is null || orientations.Length == 0)
        {
            throw new ArgumentException("At least one orientation is required.", nameof(orientations));
        }

        _items = orientations.Distinct().OrderBy(o => (int)o).ToArray();
    }

    public static OrientationSet From(params Orientation[] orientations) => new(orientations);

    public static OrientationSet From(IEnumerable<Orientation> orientations)
    {
        ArgumentNullException.ThrowIfNull(orientations);
        return new OrientationSet(orientations.ToArray());
    }

    public int Count => _items?.Length ?? 0;

    public bool IsEmpty => Count == 0;

    public IReadOnlyList<Orientation> Items => _items ?? Array.Empty<Orientation>();

    public bool Contains(Orientation orientation)
    {
        if (_items is null)
        {
            return false;
        }

        foreach (var item in _items)
        {
            if (item == orientation)
            {
                return true;
            }
        }

        return false;
    }

    public static implicit operator OrientationSet(Orientation orientation) => From(orientation);

    public bool Equals(OrientationSet other)
    {
        if (Count != other.Count)
        {
            return false;
        }

        for (var i = 0; i < Count; i++)
        {
            if (_items![i] != other._items![i])
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is OrientationSet other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        if (_items is not null)
        {
            foreach (var item in _items)
            {
                hash.Add(item);
            }
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(OrientationSet left, OrientationSet right) => left.Equals(right);

    public static bool operator !=(OrientationSet left, OrientationSet right) => !left.Equals(right);

    public IEnumerator<Orientation> GetEnumerator() =>
        ((IEnumerable<Orientation>)(_items ?? Array.Empty<Orientation>())).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => $"[{string.Join(", ", _items ?? Array.Empty<Orientation>())}]";
}
