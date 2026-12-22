using Compacty.Palletization.Domain;
using Compacty.Palletization.Geometry;
using Compacty.Palletization.Rules;

namespace Compacty.Palletization.Optimization;

/// <summary>Mutable incremental state of one pallet during placement search.</summary>
internal sealed class PalletSearchState
{
    private readonly int _overhangTolerance;
    private readonly int _heightTolerance;

    public PalletSpec Pallet { get; }
    public List<PlacedBox> Boxes { get; } = new();
    public List<Vec3> ExtremePoints { get; } = new() { Vec3.Zero };
    public HashSet<Vec3> ExtremePointSet { get; } = new() { Vec3.Zero };
    public Dictionary<int, List<Box3>> BoxesByTop { get; } = new();
    public SortedSet<int> ZLevels { get; } = new() { 0 };
    public long OccupiedVolume { get; private set; }

    public PalletSearchState(PalletSpec pallet, int overhangTolerance, int heightTolerance)
    {
        Pallet = pallet ?? throw new ArgumentNullException(nameof(pallet));
        _overhangTolerance = overhangTolerance;
        _heightTolerance = heightTolerance;
    }

    private PalletSearchState(
        PalletSearchState source)
        : this(source.Pallet, source._overhangTolerance, source._heightTolerance)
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
    }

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
