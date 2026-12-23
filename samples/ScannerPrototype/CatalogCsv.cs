using System.Text;
using System.Text.Json;

namespace Compacty.Palletization.ScanPrototype;

internal static class CatalogCsv
{
    private static readonly Dictionary<string, string> HeaderAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["typeid"] = "typeId",
        ["sku"] = "typeId",
        ["skuid"] = "typeId",
        ["id"] = "typeId",
        ["код"] = "typeId",
        ["артикул"] = "typeId",
        ["name"] = "name",
        ["title"] = "name",
        ["наименование"] = "name",
        ["название"] = "name",
        ["описание"] = "name",
        ["level"] = "level",
        ["packlevel"] = "level",
        ["уровень"] = "level",
        ["типупаковки"] = "level",
        ["gtin"] = "codes",
        ["gtin14"] = "codes",
        ["gtin13"] = "codes",
        ["ean"] = "codes",
        ["ean13"] = "codes",
        ["ean14"] = "codes",
        ["sscc"] = "codes",
        ["sscc18"] = "codes",
        ["barcode"] = "codes",
        ["barcodes"] = "codes",
        ["штрихкод"] = "codes",
        ["штрихкоды"] = "codes",
        ["width"] = "width",
        ["widthmm"] = "width",
        ["ширина"] = "width",
        ["w"] = "width",
        ["depth"] = "depth",
        ["depthmm"] = "depth",
        ["length"] = "depth",
        ["длина"] = "depth",
        ["глубина"] = "depth",
        ["d"] = "depth",
        ["height"] = "height",
        ["heightmm"] = "height",
        ["высота"] = "height",
        ["h"] = "height",
        ["weightgrams"] = "weightGrams",
        ["weightg"] = "weightGrams",
        ["weight"] = "weightGrams",
        ["вес"] = "weightGrams",
        ["весг"] = "weightGrams",
        ["весграмм"] = "weightGrams",
        ["весвграммах"] = "weightGrams",
        ["allowedorientations"] = "allowedOrientations",
        ["orientations"] = "allowedOrientations",
        ["ориентации"] = "allowedOrientations",
        ["допустимыеориентации"] = "allowedOrientations",
        ["tags"] = "tags",
        ["теги"] = "tags",
        ["метки"] = "tags",
        ["casetypeid"] = "caseTypeId",
        ["casetype"] = "caseTypeId",
        ["parenttypeid"] = "caseTypeId",
        ["родительскийтип"] = "caseTypeId",
        ["типкороба"] = "caseTypeId",
        ["unitspercase"] = "unitsPerCase",
        ["qtypercase"] = "unitsPerCase",
        ["штвкоробе"] = "unitsPerCase",
        ["количествовкоробе"] = "unitsPerCase",
        ["palletid"] = "palletId",
        ["паллета"] = "palletId",
        ["idпаллеты"] = "palletId",
    };

    public static CatalogFile Parse(string text, string path)
    {
        var delimiter = DetectDelimiter(text);
        var rows = ParseRows(text, delimiter, path);
        if (rows.Count == 0)
        {
            throw new PrototypeException(2, $"Catalog CSV '{path}' is empty.");
        }

        var header = rows[0];
        var scalarColumns = new Dictionary<string, int>(StringComparer.Ordinal);
        var codeColumns = new List<int>();
        for (var column = 0; column < header.Count; column++)
        {
            var normalized = NormalizeHeader(header[column]);
            if (normalized.Length == 0 || !HeaderAliases.TryGetValue(normalized, out var canonical))
            {
                continue;
            }

            if (canonical == "codes")
            {
                codeColumns.Add(column);
                continue;
            }

            if (!scalarColumns.TryAdd(canonical, column))
            {
                throw new PrototypeException(2, $"Catalog CSV '{path}': duplicate column '{header[column].Trim()}'.");
            }
        }

        if (!scalarColumns.ContainsKey("typeId"))
        {
            throw new PrototypeException(2, $"Catalog CSV '{path}': required column 'typeId' (or sku/ean mapping) is missing.");
        }

        var products = new List<CatalogProduct>();
        for (var rowIndex = 1; rowIndex < rows.Count; rowIndex++)
        {
            var row = rows[rowIndex];
            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var rowNumber = rowIndex + 1;
            if (row.Count > header.Count && row.Skip(header.Count).Any(cell => !string.IsNullOrWhiteSpace(cell)))
            {
                throw new PrototypeException(2, $"Catalog CSV '{path}', row {rowNumber}: more cells than header columns.");
            }

            string Cell(string canonical)
            {
                return scalarColumns.TryGetValue(canonical, out var column) && column < row.Count
                    ? row[column].Trim()
                    : "";
            }

            var typeId = Cell("typeId");
            if (typeId.Length == 0)
            {
                throw new PrototypeException(2, $"Catalog CSV '{path}', row {rowNumber}: typeId is required.");
            }

            var width = ParseOptionalInt(Cell("width"), path, rowNumber, "width");
            var depth = ParseOptionalInt(Cell("depth"), path, rowNumber, "depth");
            var height = ParseOptionalInt(Cell("height"), path, rowNumber, "height");
            if ((width is null) != (depth is null) || (width is null) != (height is null))
            {
                throw new PrototypeException(2, $"Catalog CSV '{path}', row {rowNumber}: width, depth and height must be filled together.");
            }

            var codes = new List<string>();
            foreach (var column in codeColumns)
            {
                if (column < row.Count)
                {
                    codes.AddRange(SplitList(row[column]));
                }
            }

            var orientations = SplitList(Cell("allowedOrientations"));
            var tags = SplitList(Cell("tags"));
            products.Add(new CatalogProduct
            {
                TypeId = typeId,
                Name = NullIfEmpty(Cell("name")),
                Level = NullIfEmpty(Cell("level")),
                CaseTypeId = NullIfEmpty(Cell("caseTypeId")),
                UnitsPerCase = ParseOptionalInt(Cell("unitsPerCase"), path, rowNumber, "unitsPerCase"),
                PalletId = NullIfEmpty(Cell("palletId")),
                Barcodes = codes,
                Size = width is not null
                    ? new SizeDefinition { Width = width.Value, Depth = depth!.Value, Height = height!.Value }
                    : null,
                WeightGrams = ParseOptionalInt(Cell("weightGrams"), path, rowNumber, "weightGrams") ?? 0,
                AllowedOrientations = orientations.Count > 0 ? orientations : null,
                Tags = tags.Count > 0 ? tags : null,
            });
        }

        if (products.Count == 0)
        {
            throw new PrototypeException(2, $"Catalog CSV '{path}' has no product rows.");
        }

        return new CatalogFile
        {
            Pallets =
            [
                new PalletDefinition { Id = "pallet-a", Width = 1200, Depth = 800, MaxHeight = 1200 },
                new PalletDefinition { Id = "pallet-b", Width = 1200, Depth = 800, MaxHeight = 1200 },
            ],
            Settings = new RequestSettings
            {
                Support = new SupportSettings
                {
                    MinSupportRatio = JsonSerializer.SerializeToElement("1"),
                    SupportTolerance = JsonSerializer.SerializeToElement("0"),
                },
                Boundaries = new BoundarySettings(),
                Gates = new GateSettings(),
                Chunk = new ChunkSettings { MaxChunkVolumeMm3 = 300_000_000 },
            },
            Products = products,
        };
    }

    private static char DetectDelimiter(string text)
    {
        var firstLine = "";
        foreach (var line in text.Split('\n'))
        {
            var candidate = line.TrimEnd('\r');
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                firstLine = candidate;
                break;
            }
        }

        var best = ',';
        var bestCount = -1;
        foreach (var candidate in new[] { ',', ';', '\t' })
        {
            var count = 0;
            var inQuotes = false;
            foreach (var ch in firstLine)
            {
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (!inQuotes && ch == candidate)
                {
                    count++;
                }
            }

            if (count > bestCount)
            {
                best = candidate;
                bestCount = count;
            }
        }

        return best;
    }

    private static List<List<string>> ParseRows(string text, char delimiter, string path)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var fieldStarted = false;

        void FinishRow()
        {
            row.Add(field.ToString());
            field.Clear();
            fieldStarted = false;
            if (row.Count > 1 || !string.IsNullOrWhiteSpace(row[0]))
            {
                rows.Add(row);
            }

            row = [];
        }

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }

                continue;
            }

            if (ch == '"' && field.Length == 0)
            {
                inQuotes = true;
                fieldStarted = true;
            }
            else if (ch == delimiter)
            {
                row.Add(field.ToString());
                field.Clear();
                fieldStarted = true;
            }
            else if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                FinishRow();
            }
            else
            {
                field.Append(ch);
                fieldStarted = true;
            }
        }

        if (inQuotes)
        {
            throw new PrototypeException(2, $"Catalog CSV '{path}': unclosed quote.");
        }

        if (fieldStarted || row.Count > 0)
        {
            FinishRow();
        }

        return rows;
    }

    private static string NormalizeHeader(string header)
    {
        var builder = new StringBuilder(header.Length);
        foreach (var ch in header.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }

    private static List<string> SplitList(string value)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var rawPart in value.Split(['|', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            var part = rawPart.Trim();
            if (part.Length == 0 || !seen.Add(part))
            {
                continue;
            }

            result.Add(part);
        }

        return result;
    }

    private static int? ParseOptionalInt(string value, string path, int row, string field)
    {
        if (value.Length == 0)
        {
            return null;
        }

        if (!int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            throw new PrototypeException(2, $"Catalog CSV '{path}', row {row}: '{field}' must be an integer, got '{value}'.");
        }

        return parsed;
    }

    private static string? NullIfEmpty(string value)
    {
        return value.Length == 0 ? null : value;
    }
}
