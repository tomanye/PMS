using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BSC.Application.Scorecard;
using BSC.Shared;

namespace BSC.Infrastructure.Import;

/// <summary>
/// Zero-external-dependency OpenXML (.xlsx), SpreadsheetML (.xls XML), and UTF-8 CSV parser
/// tailored for "Plan 2019 (2).xlsx" (sheet "2019 plan", Ethiopian Calendar 2017-2018).
/// </summary>
public sealed class OpenXmlBscPlanParser : IBscExcelPlanParser
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    public Task<Result<ParsedBscPlanPreviewDto>> ParseAsync(
        Stream fileStream,
        string fileName,
        string? preferredSheetName = "2019 plan",
        CancellationToken ct = default)
    {
        try
        {
            var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
            List<List<string>> matrix;
            string sheetName = preferredSheetName ?? "2019 plan";

            if (ext == ".csv")
            {
                matrix = ParseCsv(fileStream);
                sheetName = "CSV";
            }
            else if (ext == ".xml" || ext == ".xls")
            {
                (sheetName, matrix) = ParseSpreadsheetMlOrFallback(fileStream, sheetName);
            }
            else
            {
                (sheetName, matrix) = ParseOpenXmlXlsx(fileStream, sheetName);
            }

            if (matrix.Count == 0)
                return Task.FromResult(Result<ParsedBscPlanPreviewDto>.Failure("The uploaded file contains no readable rows."));

            var preview = MapMatrixToPlanRows(fileName, sheetName, matrix);
            return Task.FromResult(Result<ParsedBscPlanPreviewDto>.Success(preview));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result<ParsedBscPlanPreviewDto>.Failure($"Failed to parse BSC plan spreadsheet: {ex.Message}"));
        }
    }

    private static (string SheetName, List<List<string>> Rows) ParseOpenXmlXlsx(Stream stream, string preferredSheetName)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        var sharedStrings = new List<string>();
        var ssEntry = zip.GetEntry("xl/sharedStrings.xml");
        if (ssEntry is not null)
        {
            using var ssStream = ssEntry.Open();
            var ssDoc = XDocument.Load(ssStream);
            foreach (var si in ssDoc.Descendants(MainNs + "si"))
            {
                var sb = new StringBuilder();
                foreach (var t in si.Descendants(MainNs + "t"))
                    sb.Append(t.Value);
                sharedStrings.Add(sb.ToString());
            }
        }

        string targetSheetPath = "xl/worksheets/sheet1.xml";
        string detectedSheetName = preferredSheetName;

        var wbEntry = zip.GetEntry("xl/workbook.xml");
        var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");
        if (wbEntry is not null && relsEntry is not null)
        {
            using var wbStream = wbEntry.Open();
            using var relStream = relsEntry.Open();
            var wbDoc = XDocument.Load(wbStream);
            var relDoc = XDocument.Load(relStream);

            var relMap = relDoc.Descendants(PkgRelNs + "Relationship")
                .Where(r => r.Attribute("Id") != null && r.Attribute("Target") != null)
                .ToDictionary(r => r.Attribute("Id")!.Value, r => r.Attribute("Target")!.Value);

            var sheets = wbDoc.Descendants(MainNs + "sheet").ToList();
            var chosen = sheets.FirstOrDefault(s =>
                    string.Equals(s.Attribute("name")?.Value?.Trim(), preferredSheetName, StringComparison.OrdinalIgnoreCase))
                ?? sheets.FirstOrDefault(s =>
                    s.Attribute("name")?.Value?.Contains("2019", StringComparison.OrdinalIgnoreCase) == true)
                ?? sheets.FirstOrDefault();

            if (chosen is not null)
            {
                detectedSheetName = chosen.Attribute("name")?.Value ?? detectedSheetName;
                var rId = chosen.Attribute(RelNs + "id")?.Value;
                if (!string.IsNullOrEmpty(rId) && relMap.TryGetValue(rId, out var relTarget))
                {
                    targetSheetPath = relTarget.StartsWith('/') ? relTarget.TrimStart('/') : $"xl/{relTarget.TrimStart('/')}";
                }
            }
        }

        var sheetEntry = zip.GetEntry(targetSheetPath)
            ?? zip.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("No worksheet XML found inside the .xlsx archive.");

        using var sStream = sheetEntry.Open();
        var sheetDoc = XDocument.Load(sStream);
        var rows = new List<List<string>>();

        foreach (var rowEl in sheetDoc.Descendants(MainNs + "row"))
        {
            var cells = new SortedDictionary<int, string>();
            foreach (var c in rowEl.Elements(MainNs + "c"))
            {
                var cellRef = c.Attribute("r")?.Value;
                var colIndex = string.IsNullOrEmpty(cellRef) ? (cells.Count == 0 ? 0 : cells.Keys.Max() + 1) : ColumnRefToIndex(cellRef);
                var cellType = c.Attribute("t")?.Value;
                string value = string.Empty;

                if (cellType == "s")
                {
                    var idxStr = c.Element(MainNs + "v")?.Value;
                    if (int.TryParse(idxStr, out var ssIdx) && ssIdx >= 0 && ssIdx < sharedStrings.Count)
                        value = sharedStrings[ssIdx];
                }
                else if (cellType == "inlineStr")
                {
                    value = string.Concat(c.Descendants(MainNs + "t").Select(t => t.Value));
                }
                else
                {
                    value = c.Element(MainNs + "v")?.Value ?? string.Empty;
                }

                cells[colIndex] = value.Trim();
            }

            if (cells.Count == 0) continue;
            var maxCol = cells.Keys.Max();
            var list = Enumerable.Repeat(string.Empty, maxCol + 1).ToList();
            foreach (var kv in cells) list[kv.Key] = kv.Value;
            if (list.Any(x => !string.IsNullOrWhiteSpace(x)))
                rows.Add(list);
        }

        return (detectedSheetName, rows);
    }

    private static (string SheetName, List<List<string>> Rows) ParseSpreadsheetMlOrFallback(Stream stream, string preferredSheetName)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd();
        if (text.TrimStart().StartsWith('<'))
        {
            XNamespace ss = "urn:schemas-microsoft-com:office:spreadsheet";
            var doc = XDocument.Parse(text);
            var ws = doc.Descendants(ss + "Worksheet")
                .FirstOrDefault(w => string.Equals(w.Attribute(ss + "Name")?.Value, preferredSheetName, StringComparison.OrdinalIgnoreCase))
                ?? doc.Descendants(ss + "Worksheet").FirstOrDefault();

            var rows = new List<List<string>>();
            if (ws is not null)
            {
                foreach (var r in ws.Descendants(ss + "Row"))
                {
                    var vals = r.Elements(ss + "Cell").Select(c => c.Element(ss + "Data")?.Value?.Trim() ?? string.Empty).ToList();
                    if (vals.Any(v => !string.IsNullOrWhiteSpace(v)))
                        rows.Add(vals);
                }
                return (ws.Attribute(ss + "Name")?.Value ?? preferredSheetName, rows);
            }
        }

        stream.Position = 0;
        return (preferredSheetName, ParseCsv(stream));
    }

    private static List<List<string>> ParseCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var rows = new List<List<string>>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            rows.Add(SplitCsvLine(line));
        }
        return rows;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(current.ToString().Trim());
                current.Clear();
            }
            else current.Append(c);
        }
        result.Add(current.ToString().Trim());
        return result;
    }

    private static int ColumnRefToIndex(string cellRef)
    {
        var colPart = Regex.Match(cellRef, @"^[A-Za-z]+").Value.ToUpperInvariant();
        int idx = 0;
        foreach (char c in colPart)
            idx = idx * 26 + (c - 'A' + 1);
        return Math.Max(0, idx - 1);
    }

    private static ParsedBscPlanPreviewDto MapMatrixToPlanRows(string fileName, string sheetName, List<List<string>> matrix)
    {
        // Locate header row containing Ethiopian quarter tokens or Objective/KPI/Baseline markers
        int headerIdx = 0;
        for (int i = 0; i < Math.Min(matrix.Count, 12); i++)
        {
            var joined = string.Join(" ", matrix[i]);
            if (joined.Contains("ሐ/ነ/መ", StringComparison.OrdinalIgnoreCase) ||
                joined.Contains("መነሻ", StringComparison.OrdinalIgnoreCase) ||
                joined.Contains("Baseline", StringComparison.OrdinalIgnoreCase) ||
                joined.Contains("KPI", StringComparison.OrdinalIgnoreCase))
            {
                headerIdx = i;
                break;
            }
        }

        var headers = matrix[headerIdx];
        int FindCol(params string[] tokens)
        {
            for (int c = 0; c < headers.Count; c++)
            {
                var h = headers[c];
                if (tokens.Any(t => h.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    return c;
            }
            return -1;
        }

        int colPersp = FindCol("Perspective", "ዕይታ");
        int colObj = FindCol("Objective", "ዓላማ", "ስትራቴጂክ");
        int colInit = FindCol("Initiative", "ተግባር", "ኢኒሼቲቭ");
        int colKpi = FindCol("KPI", "መለኪያ", "Indicator");
        int colUnit = FindCol("Unit", "መለኪያ አሃድ");
        int colWeight = FindCol("Weight", "ክብደት");
        int colBase = FindCol("Baseline", "መነሻ");
        int colQ1 = FindCol("ሐ/ነ/መ", "Q1");
        int colQ2 = FindCol("ጥ/ሕ/ታ", "Q2");
        int colQ3 = FindCol("ጥ/የ/መ", "Q3");
        int colQ4 = FindCol("ሚ/ግ/ሰ", "Q4");
        int colHalf = FindCol("6 ወር", "Half", "ግማሽ");
        int colAnnual = FindCol("Annual", "ዓመታዊ", "2019");
        int colOwner = FindCol("Responsible", "Owner", "ኃላፊ", "ክፍል", "ፈጻሚ");

        // Positional defaults aligned with Plan 2019 (2).xlsx layout if header labels are abbreviated
        if (colObj < 0) colObj = 1;
        if (colKpi < 0) colKpi = Math.Min(2, Math.Max(0, headers.Count - 1));
        if (colBase < 0 && headers.Count > 4) colBase = 4;
        if (colQ1 < 0 && headers.Count > 5) colQ1 = 5;
        if (colQ2 < 0 && headers.Count > 6) colQ2 = 6;
        if (colQ3 < 0 && headers.Count > 7) colQ3 = 7;
        if (colQ4 < 0 && headers.Count > 8) colQ4 = 8;
        if (colHalf < 0 && headers.Count > 9) colHalf = 9;
        if (colAnnual < 0 && headers.Count > 10) colAnnual = 10;
        if (colOwner < 0 && headers.Count > 11) colOwner = headers.Count - 1;

        string Cell(List<string> row, int idx) => idx >= 0 && idx < row.Count ? row[idx].Trim() : string.Empty;

        var parsedRows = new List<ParsedBscPlanRowDto>();
        PerspectiveKind currentPerspective = PerspectiveKind.InternalProcess;
        string currentObjective = "Strategic Objective";

        for (int r = headerIdx + 1; r < matrix.Count; r++)
        {
            var row = matrix[r];
            var joined = string.Join(" ", row).Trim();
            if (string.IsNullOrWhiteSpace(joined)) continue;

            // Detect section banner row for one of the 4 classical BSC perspectives
            var detectedPersp = BscBilingualCatalog.DetectPerspectiveFromText(Cell(row, colPersp))
                             ?? BscBilingualCatalog.DetectPerspectiveFromText(joined);
            if (detectedPersp.HasValue)
                currentPerspective = detectedPersp.Value;

            var rawObj = Cell(row, colObj);
            if (!string.IsNullOrWhiteSpace(rawObj))
                currentObjective = rawObj;

            var kpiText = Cell(row, colKpi);
            if (string.IsNullOrWhiteSpace(kpiText))
                continue; // Pure perspective header row without KPI

            var initText = Cell(row, colInit);
            var unit = Cell(row, colUnit);
            var weight = ParseDec(Cell(row, colWeight), 10m);
            var baseline = ParseDec(Cell(row, colBase), 0m);
            var q1 = ParseDec(Cell(row, colQ1), 0m);
            var q2 = ParseDec(Cell(row, colQ2), 0m);
            var q3 = ParseDec(Cell(row, colQ3), 0m);
            var q4 = ParseDec(Cell(row, colQ4), 0m);
            var half = ParseDec(Cell(row, colHalf), q1 + q2);
            var annual = ParseDec(Cell(row, colAnnual), q1 + q2 + q3 + q4);
            var owner = Cell(row, colOwner);
            if (string.IsNullOrWhiteSpace(owner)) owner = "ሁሉም";

            var (measType, effectiveUnit) = InferMeasurementType(kpiText, unit);
            var polarity = InferPolarity(kpiText);
            var hasWarning = annual == 0m && q1 == 0m && q2 == 0m && q3 == 0m && q4 == 0m;
            var warningMsg = hasWarning ? "All quarterly/annual numeric targets parsed as 0." : null;

            parsedRows.Add(new ParsedBscPlanRowDto(
                r + 1,
                currentPerspective,
                BscBilingualCatalog.Perspectives[currentPerspective].AmharicName,
                currentObjective,
                null,
                string.IsNullOrWhiteSpace(initText) ? null : initText,
                kpiText,
                null,
                effectiveUnit,
                measType,
                polarity,
                weight,
                baseline,
                q1, q2, q3, q4,
                half, annual,
                owner,
                hasWarning,
                warningMsg));
        }

        var counts = Enum.GetValues<PerspectiveKind>()
            .ToDictionary(p => p, p => parsedRows.Count(r => r.Perspective == p));

        return new ParsedBscPlanPreviewDto(
            fileName,
            sheetName,
            parsedRows.Count,
            parsedRows.Count(r => !r.HasWarning),
            parsedRows.Count(r => r.HasWarning),
            counts,
            parsedRows);
    }

    private static decimal ParseDec(string raw, decimal fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        var cleaned = raw.Replace(",", "").Replace("%", "").Replace("ብር", "").Replace("ETB", "", StringComparison.OrdinalIgnoreCase).Trim();
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : fallback;
    }

    private static (KpiMeasurementType Type, string Unit) InferMeasurementType(string kpiText, string rawUnit)
    {
        if (rawUnit.Contains('%') || kpiText.Contains('%') || kpiText.Contains("መቶኛ") || kpiText.Contains("percent", StringComparison.OrdinalIgnoreCase))
            return (KpiMeasurementType.Percentage, "%");
        if (rawUnit.Contains("ብር") || rawUnit.Contains("ETB", StringComparison.OrdinalIgnoreCase) || kpiText.Contains("ብር") || kpiText.Contains("ገቢ") || kpiText.Contains("በጀት"))
            return (KpiMeasurementType.CurrencyEtb, "ETB");
        if (kpiText.Contains("ጊዜ") || kpiText.Contains("ቀን") || kpiText.Contains("ሰዓት") || kpiText.Contains("Days", StringComparison.OrdinalIgnoreCase))
            return (KpiMeasurementType.DurationTime, string.IsNullOrWhiteSpace(rawUnit) ? "Days" : rawUnit);
        if (kpiText.Contains("ብዛት") || kpiText.Contains("ቁጥር") || kpiText.Contains("Count", StringComparison.OrdinalIgnoreCase))
            return (KpiMeasurementType.NumberCount, string.IsNullOrWhiteSpace(rawUnit) ? "Count" : rawUnit);
        return (KpiMeasurementType.Percentage, string.IsNullOrWhiteSpace(rawUnit) ? "%" : rawUnit);
    }

    private static KpiPolarity InferPolarity(string kpiText)
    {
        if (kpiText.Contains("መቀነስ") || kpiText.Contains("ቅነሳ") || kpiText.Contains("ብክነት") ||
            kpiText.Contains("ጊዜ") || kpiText.Contains("reduce", StringComparison.OrdinalIgnoreCase) ||
            kpiText.Contains("cost", StringComparison.OrdinalIgnoreCase))
            return KpiPolarity.LowerIsBetter;
        return KpiPolarity.HigherIsBetter;
    }
}
