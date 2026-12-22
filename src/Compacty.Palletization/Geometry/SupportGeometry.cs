using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Geometry;

public static class SupportGeometry
{
    /// <summary>
    /// Area of the base covered by the pallet top (only at z = 0 and only inside [0, W] x [0, D])
    /// and/or by top faces of already placed boxes whose top equals the base height.
    /// Overhang beyond the pallet is never supported by the pallet.
    /// </summary>
    public static long SupportArea(Box3 baseBox, PalletSpec pallet, IEnumerable<Box3> placedBoxes)
    {
        ArgumentNullException.ThrowIfNull(placedBoxes);

        var rectangles = new List<Rect2>();
        if (baseBox.Min.Z == 0)
        {
            AddClipped(rectangles, baseBox, 0, pallet.Width, 0, pallet.Depth);
        }

        foreach (var box in placedBoxes)
        {
            if (box.Max.Z == baseBox.Min.Z)
            {
                AddClipped(rectangles, baseBox, box.Min.X, box.Max.X, box.Min.Y, box.Max.Y);
            }
        }

        return UnionArea(rectangles);
    }

    public static Ratio SupportRatio(Box3 baseBox, PalletSpec pallet, IEnumerable<Box3> placedBoxes)
    {
        var baseArea = (long)baseBox.Width * baseBox.Depth;
        if (baseArea <= 0)
        {
            return Ratio.Zero;
        }

        var supported = SupportArea(baseBox, pallet, placedBoxes);
        return Ratio.Create(supported, baseArea);
    }

    private static void AddClipped(List<Rect2> rectangles, Box3 baseBox, int minX, int maxX, int minY, int maxY)
    {
        var x1 = Math.Max(baseBox.Min.X, minX);
        var x2 = Math.Min(baseBox.Max.X, maxX);
        var y1 = Math.Max(baseBox.Min.Y, minY);
        var y2 = Math.Min(baseBox.Max.Y, maxY);
        if (x1 < x2 && y1 < y2)
        {
            rectangles.Add(new Rect2(x1, x2, y1, y2));
        }
    }

    private static long UnionArea(List<Rect2> rectangles)
    {
        if (rectangles.Count == 0)
        {
            return 0;
        }

        var xs = rectangles
            .SelectMany(r => new[] { r.X1, r.X2 })
            .Distinct()
            .OrderBy(x => x)
            .ToArray();

        long area = 0;
        var intervals = new List<(int Start, int End)>();
        for (var i = 0; i + 1 < xs.Length; i++)
        {
            var x1 = xs[i];
            var x2 = xs[i + 1];
            if (x1 == x2)
            {
                continue;
            }

            intervals.Clear();
            foreach (var r in rectangles)
            {
                if (r.X1 <= x1 && x2 <= r.X2)
                {
                    intervals.Add((r.Y1, r.Y2));
                }
            }

            if (intervals.Count == 0)
            {
                continue;
            }

            intervals.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));
            long coveredY = 0;
            var currentStart = intervals[0].Start;
            var currentEnd = intervals[0].End;
            for (var k = 1; k < intervals.Count; k++)
            {
                var next = intervals[k];
                if (next.Start > currentEnd)
                {
                    coveredY += currentEnd - currentStart;
                    currentStart = next.Start;
                    currentEnd = next.End;
                }
                else if (next.End > currentEnd)
                {
                    currentEnd = next.End;
                }
            }

            coveredY += currentEnd - currentStart;
            area += coveredY * (x2 - x1);
        }

        return area;
    }

    private readonly record struct Rect2(int X1, int X2, int Y1, int Y2);
}
