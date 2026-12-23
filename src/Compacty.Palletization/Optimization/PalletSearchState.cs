using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>Mutable incremental state of one pallet during placement search.</summary>
internal sealed class PalletSearchState
{
    private readonly int _overhangTolerance;
    private readonly int _heightTolerance;
    private readonly bool _trackEmptySpaces;

    public PalletSpec Pallet { get; }
    public List<PlacedBox> Boxes { get; } = new();
    public List<Vec3> ExtremePoints { get; } = new() { Vec3.Zero };
    public HashSet<Vec3> ExtremePointSet { get; } = new() { Vec3.Zero };
    public Dictionary<int, List<Box3>> BoxesByTop { get; } = new();
    public SortedSet<int> ZLevels { get; } = new() { 0 };
    public List<Box3> EmptySpaces { get; } = new();
    public long OccupiedVolume { get; private set; }

    public PalletSearchState(
        PalletSpec pallet,
        int overhangTolerance,
        int heightTolerance,
        bool trackEmptySpaces = false)
    {
        Pallet = pallet ?? throw new ArgumentNullException(nameof(pallet));
        _overhangTolerance = overhangTolerance;
        _heightTolerance = heightTolerance;
        _trackEmptySpaces = trackEmptySpaces;
        if (_trackEmptySpaces)
        {
            EmptySpaces.Add(new Box3(
                new Vec3(-overhangTolerance, -overhangTolerance, 0),
                new Vec3(
                    pallet.Width + overhangTolerance,
                    pallet.Depth + overhangTolerance,
                    pallet.MaxHeight + heightTolerance)));
        }
    }

    private PalletSearchState(
        PalletSearchState source)
        : this(source.Pallet, source._overhangTolerance, source._heightTolerance, source._trackEmptySpaces)
    {
        Boxes.AddRange(source.Boxes);

        ExtremePoints.Clear();
        ExtremePoints.AddRange(source.ExtremePoints);
        ExtremePointSet.Clear();
        ExtremePointSet.UnionWith(source.ExtremePointSet);

        BoxesByTop.Clear();
        foreach (var (top, boxes) in source.BoxesByTop)
        {
            BoxesByTop.Add(top, new List<Box3>(boxes));
        }

        ZLevels.Clear();
        ZLevels.UnionWith(source.ZLevels);
        EmptySpaces.Clear();
        if (_trackEmptySpaces)
        {
            EmptySpaces.AddRange(source.EmptySpaces);
        }

        OccupiedVolume = source.OccupiedVolume;
    }

    public PalletSearchState Clone() => new(this);

    public void Add(PlacedBox placedBox)
    {
        Boxes.Add(placedBox);
        var box = placedBox.Box;
        OccupiedVolume += ((long)box.Width * box.Depth) * box.Height;

        if (!BoxesByTop.TryGetValue(box.MaxZ, out var levelBoxes))
        {
            levelBoxes = new List<Box3>();
            BoxesByTop[box.MaxZ] = levelBoxes;
        }

        levelBoxes.Add(box);
        ZLevels.Add(box.MaxZ);

        // Only the newly placed box can turn a previously valid extreme point into an interior point.
        for (var i = ExtremePoints.Count - 1; i >= 0; i--)
        {
            var point = ExtremePoints[i];
            if (IsStrictlyInside(point, box))
            {
                ExtremePoints.RemoveAt(i);
                ExtremePointSet.Remove(point);
            }
        }

        AddExtremePoint(new Vec3(box.MaxX, box.MinY, box.MinZ));
        AddExtremePoint(new Vec3(box.MinX, box.MaxY, box.MinZ));
        AddExtremePoint(new Vec3(box.MinX, box.MinY, box.MaxZ));

        if (_trackEmptySpaces)
        {
            UpdateEmptySpaces(box);
        }
    }

    private void UpdateEmptySpaces(Box3 box)
    {
        var next = new List<Box3>(EmptySpaces.Count * 2);
        foreach (var space in EmptySpaces)
        {
            if (!BoxGeometry.Overlaps(space, box))
            {
                next.Add(space);
                continue;
            }

            if (box.Min.X > space.Min.X)
            {
                next.Add(new Box3(space.Min.X, space.Min.Y, space.Min.Z, box.Min.X, space.Max.Y, space.Max.Z));
            }

            if (box.Max.X < space.Max.X)
            {
                next.Add(new Box3(box.Max.X, space.Min.Y, space.Min.Z, space.Max.X, space.Max.Y, space.Max.Z));
            }

            if (box.Min.Y > space.Min.Y)
            {
                next.Add(new Box3(space.Min.X, space.Min.Y, space.Min.Z, space.Max.X, box.Min.Y, space.Max.Z));
            }

            if (box.Max.Y < space.Max.Y)
            {
                next.Add(new Box3(space.Min.X, box.Max.Y, space.Min.Z, space.Max.X, space.Max.Y, space.Max.Z));
            }

            if (box.Min.Z > space.Min.Z)
            {
                next.Add(new Box3(space.Min.X, space.Min.Y, space.Min.Z, space.Max.X, space.Max.Y, box.Min.Z));
            }

            if (box.Max.Z < space.Max.Z)
            {
                next.Add(new Box3(space.Min.X, space.Min.Y, box.Max.Z, space.Max.X, space.Max.Y, space.Max.Z));
            }
        }

        PruneContainedSpaces(next);
        EmptySpaces.Clear();
        EmptySpaces.AddRange(next);
    }

    private static void PruneContainedSpaces(List<Box3> spaces)
    {
        if (spaces.Count <= 1)
        {
            return;
        }

        var kept = new List<Box3>(spaces.Count);
        for (var i = 0; i < spaces.Count; i++)
        {
            var candidate = spaces[i];
            var contained = false;
            for (var j = 0; j < spaces.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var other = spaces[j];
                if (!ContainsSpace(other, candidate))
                {
                    continue;
                }

                // Equal spaces keep only the earlier occurrence.
                if (!ContainsSpace(candidate, other) || j < i)
                {
                    contained = true;
                    break;
                }
            }

            if (!contained)
            {
                kept.Add(candidate);
            }
        }

        spaces.Clear();
        spaces.AddRange(kept);
    }

    private static bool ContainsSpace(Box3 outer, Box3 inner) =>
        outer.Min.X <= inner.Min.X &&
        outer.Min.Y <= inner.Min.Y &&
        outer.Min.Z <= inner.Min.Z &&
        inner.Max.X <= outer.Max.X &&
        inner.Max.Y <= outer.Max.Y &&
        inner.Max.Z <= outer.Max.Z;

    private void AddExtremePoint(Vec3 point)
    {
        if (point.X < -_overhangTolerance || point.X > Pallet.Width + _overhangTolerance)
        {
            return;
        }

        if (point.Y < -_overhangTolerance || point.Y > Pallet.Depth + _overhangTolerance)
        {
            return;
        }

        if (point.Z < 0 || point.Z > Pallet.MaxHeight + _heightTolerance)
        {
            return;
        }

        foreach (var placedBox in Boxes)
        {
            if (IsStrictlyInside(point, placedBox.Box))
            {
                return;
            }
        }

        if (ExtremePointSet.Add(point))
        {
            ExtremePoints.Add(point);
        }
    }

    private static bool IsStrictlyInside(Vec3 point, Box3 box) =>
        box.Min.X < point.X && point.X < box.Max.X &&
        box.Min.Y < point.Y && point.Y < box.Max.Y &&
        box.Min.Z < point.Z && point.Z < box.Max.Z;
}
