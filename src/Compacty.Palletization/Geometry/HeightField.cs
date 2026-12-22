namespace Compacty.Palletization.Geometry;

/// <summary>
/// Exact piecewise-constant height map h(x, y) built on coordinate-compressed X/Y edges of boxes.
/// </summary>
public sealed class HeightField
{
    private readonly int[,] _heights;

    public int[] XEdges { get; }
    public int[] YEdges { get; }

    public int CellCountX => Math.Max(0, XEdges.Length - 1);
    public int CellCountY => Math.Max(0, YEdges.Length - 1);

    public bool IsEmpty => CellCountX == 0 || CellCountY == 0;

    private HeightField(int[] xEdges, int[] yEdges, int[,] heights)
    {
        XEdges = xEdges;
        YEdges = yEdges;
        _heights = heights;
    }

    public static HeightField Build(IEnumerable<Box3> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        var list = boxes.ToList();
        if (list.Count == 0)
        {
            return new HeightField(Array.Empty<int>(), Array.Empty<int>(), new int[0, 0]);
        }

        var xEdges = list.SelectMany(b => new[] { b.MinX, b.MaxX }).Distinct().OrderBy(x => x).ToArray();
        var yEdges = list.SelectMany(b => new[] { b.MinY, b.MaxY }).Distinct().OrderBy(y => y).ToArray();
        var heights = new int[xEdges.Length - 1, yEdges.Length - 1];

        foreach (var box in list)
        {
            var startX = Array.BinarySearch(xEdges, box.MinX);
            var endX = Array.BinarySearch(xEdges, box.MaxX);
            var startY = Array.BinarySearch(yEdges, box.MinY);
            var endY = Array.BinarySearch(yEdges, box.MaxY);
            if (startX < 0 || endX < 0 || startY < 0 || endY < 0)
            {
                throw new InvalidOperationException("Box edge was not found in the compressed grid.");
            }

            for (var ix = startX; ix < endX; ix++)
            {
                for (var iy = startY; iy < endY; iy++)
                {
                    if (box.Max.Z > heights[ix, iy])
                    {
                        heights[ix, iy] = box.Max.Z;
                    }
                }
            }
        }

        return new HeightField(xEdges, yEdges, heights);
    }

    public int GetHeight(int ix, int iy) => _heights[ix, iy];

    public int MinCoveredHeight()
    {
        var min = int.MaxValue;
        for (var ix = 0; ix < CellCountX; ix++)
        {
            for (var iy = 0; iy < CellCountY; iy++)
            {
                var h = _heights[ix, iy];
                if (h > 0 && h < min)
                {
                    min = h;
                }
            }
        }

        return min == int.MaxValue ? 0 : min;
    }

    public int MaxHeight()
    {
        var max = 0;
        for (var ix = 0; ix < CellCountX; ix++)
        {
            for (var iy = 0; iy < CellCountY; iy++)
            {
                if (_heights[ix, iy] > max)
                {
                    max = _heights[ix, iy];
                }
            }
        }

        return max;
    }
}
