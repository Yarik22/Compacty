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
        if (boxes is Box3[] array)
        {
            return BuildList(array, array.Length);
        }

        if (boxes is IReadOnlyList<Box3> readOnlyList)
        {
            return BuildList(readOnlyList, readOnlyList.Count);
        }

        var list = boxes.ToList();
        return BuildList(list, list.Count);
    }

    internal static HeightField Build(Box3[] boxes, int count)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        return BuildList(boxes, count);
    }

    private static HeightField BuildList(IReadOnlyList<Box3> list, int count)
    {
        if (count <= 0)
        {
            return new HeightField(Array.Empty<int>(), Array.Empty<int>(), new int[0, 0]);
        }

        var xScratch = new int[count * 2];
        var yScratch = new int[count * 2];
        for (var i = 0; i < count; i++)
        {
            var box = list[i];
            xScratch[i * 2] = box.MinX;
            xScratch[i * 2 + 1] = box.MaxX;
            yScratch[i * 2] = box.MinY;
            yScratch[i * 2 + 1] = box.MaxY;
        }

        Array.Sort(xScratch);
        Array.Sort(yScratch);
        var xEdges = Deduplicate(xScratch);
        var yEdges = Deduplicate(yScratch);
        var heights = new int[xEdges.Length - 1, yEdges.Length - 1];

        for (var boxIndex = 0; boxIndex < count; boxIndex++)
        {
            var box = list[boxIndex];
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

    private static int[] Deduplicate(int[] sorted)
    {
        var count = 0;
        for (var i = 0; i < sorted.Length; i++)
        {
            if (i == 0 || sorted[i] != sorted[i - 1])
            {
                sorted[count++] = sorted[i];
            }
        }

        if (count == sorted.Length)
        {
            return sorted;
        }

        var result = new int[count];
        Array.Copy(sorted, result, count);
        return result;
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
