using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BSC.Application.Analytics;
using BSC.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BSC.Infrastructure.Analytics;

public sealed class EnterpriseReportExportEngine : IReportExportEngine
{
    public (byte[] Content, string ContentType, string FileExtension) ExportReport(GeneratedReportDto report, ExportFormat format) =>
        format switch
        {
            ExportFormat.Csv => (BuildCsv(report), "text/csv; charset=utf-8", "csv"),
            ExportFormat.Excel => (BuildSpreadsheetMl(report), "application/vnd.ms-excel", "xls"),
            ExportFormat.HtmlPrintable => (BuildPrintableHtml(report), "text/html; charset=utf-8", "html"),
            ExportFormat.Pdf => (BuildPdfDocument(report), "application/pdf", "pdf"),
            _ => (BuildCsv(report), "text/csv; charset=utf-8", "csv")
        };

    private static byte[] BuildCsv(GeneratedReportDto report)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"\"Report\",\"{EscapeCsv(report.Title)}\",\"Scope\",\"{EscapeCsv(report.ScopeLabel)}\",\"GeneratedUtc\",\"{report.GeneratedAtUtc:O}\",\"SummaryAveragePercent\",\"{report.SummaryAveragePercent:F2}\"");
        sb.AppendLine("Category,Code,Title,OrgUnit,Owner,Target,Actual,AchievementPercent,Status");
        foreach (var r in report.Rows)
        {
            sb.AppendLine(string.Join(",",
                $"\"{EscapeCsv(r.Category)}\"",
                $"\"{EscapeCsv(r.Code)}\"",
                $"\"{EscapeCsv(r.Title)}\"",
                $"\"{EscapeCsv(r.OrgUnitName)}\"",
                $"\"{EscapeCsv(r.Owner)}\"",
                r.Target.ToString("F2", CultureInfo.InvariantCulture),
                r.Actual.ToString("F2", CultureInfo.InvariantCulture),
                r.AchievementPercent.ToString("F2", CultureInfo.InvariantCulture),
                $"\"{EscapeCsv(r.Status)}\""));
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string EscapeCsv(string? val) => (val ?? string.Empty).Replace("\"", "\"\"");

    private static byte[] BuildSpreadsheetMl(GeneratedReportDto report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<?mso-application progid=\"Excel.Sheet\"?>");
        sb.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
        sb.AppendLine($"  <Worksheet ss:Name=\"{WebUtility.HtmlEncode(report.ReportType.ToString())}\">");
        sb.AppendLine("    <Table>");
        sb.AppendLine($"      <Row><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(report.Title)} ({WebUtility.HtmlEncode(report.ScopeLabel)})</Data></Cell></Row>");
        sb.AppendLine("      <Row><Cell><Data ss:Type=\"String\">Category</Data></Cell><Cell><Data ss:Type=\"String\">Code</Data></Cell><Cell><Data ss:Type=\"String\">Title</Data></Cell><Cell><Data ss:Type=\"String\">Org Unit</Data></Cell><Cell><Data ss:Type=\"String\">Owner</Data></Cell><Cell><Data ss:Type=\"String\">Target</Data></Cell><Cell><Data ss:Type=\"String\">Actual</Data></Cell><Cell><Data ss:Type=\"String\">Achievement %</Data></Cell><Cell><Data ss:Type=\"String\">Status</Data></Cell></Row>");
        foreach (var r in report.Rows)
        {
            sb.AppendLine($"      <Row><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(r.Category)}</Data></Cell><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(r.Code)}</Data></Cell><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(r.Title)}</Data></Cell><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(r.OrgUnitName)}</Data></Cell><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(r.Owner)}</Data></Cell><Cell><Data ss:Type=\"Number\">{r.Target.ToString("F2", CultureInfo.InvariantCulture)}</Data></Cell><Cell><Data ss:Type=\"Number\">{r.Actual.ToString("F2", CultureInfo.InvariantCulture)}</Data></Cell><Cell><Data ss:Type=\"Number\">{r.AchievementPercent.ToString("F2", CultureInfo.InvariantCulture)}</Data></Cell><Cell><Data ss:Type=\"String\">{WebUtility.HtmlEncode(r.Status)}</Data></Cell></Row>");
        }
        sb.AppendLine("    </Table>");
        sb.AppendLine("  </Worksheet>");
        sb.AppendLine("</Workbook>");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static byte[] BuildPrintableHtml(GeneratedReportDto report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\" />");
        sb.AppendLine($"<title>{WebUtility.HtmlEncode(report.Title)}</title>");
        sb.AppendLine("<style>body{font-family:Inter,Arial,sans-serif;margin:28px;color:#0f172a}h1{font-size:20px;margin:0 0 6px}p{color:#475569;font-size:13px}table{width:100%;border-collapse:collapse;margin-top:16px;font-size:12px}th,td{border:1px solid #cbd5e1;padding:7px 9px;text-align:left}th{background:#f1f5f9}@media print{.no-print{display:none}}</style>");
        sb.AppendLine("</head><body>");
        sb.AppendLine($"<div class=\"no-print\" style=\"margin-bottom:14px\"><button onclick=\"window.print()\">Print / Save PDF</button></div>");
        sb.AppendLine($"<h1>{WebUtility.HtmlEncode(report.Title)}</h1>");
        sb.AppendLine($"<p>Scope: <strong>{WebUtility.HtmlEncode(report.ScopeLabel)}</strong> | Generated: {report.GeneratedAtUtc:yyyy-MM-dd HH:mm} UTC | Summary Avg: <strong>{report.SummaryAveragePercent:F2}%</strong></p>");
        sb.AppendLine("<table><thead><tr><th>Category</th><th>Code</th><th>Title</th><th>Org Unit</th><th>Owner</th><th>Target</th><th>Actual</th><th>Achievement %</th><th>Status</th></tr></thead><tbody>");
        foreach (var r in report.Rows)
        {
            sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(r.Category)}</td><td>{WebUtility.HtmlEncode(r.Code)}</td><td>{WebUtility.HtmlEncode(r.Title)}</td><td>{WebUtility.HtmlEncode(r.OrgUnitName)}</td><td>{WebUtility.HtmlEncode(r.Owner)}</td><td>{r.Target:N2}</td><td>{r.Actual:N2}</td><td><strong>{r.AchievementPercent:F2}%</strong></td><td>{WebUtility.HtmlEncode(r.Status)}</td></tr>");
        }
        sb.AppendLine("</tbody></table></body></html>");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static byte[] BuildPdfDocument(GeneratedReportDto report)
    {
        // Pure deterministic PDF 1.4 generator with valid byte xref table (zero native binary dependencies).
        var lines = new List<string>
        {
            $"{report.Title} ({report.ScopeLabel})",
            $"Generated UTC: {report.GeneratedAtUtc:yyyy-MM-dd HH:mm} | Avg Score: {report.SummaryAveragePercent:F2}% | Rows: {report.Rows.Count}",
            "-------------------------------------------------------------------------------------------------"
        };
        foreach (var r in report.Rows.Take(45))
        {
            var title = r.Title.Length > 34 ? r.Title[..34] + "..." : r.Title;
            lines.Add($"{r.Code,-10} | {r.Category,-16} | {title,-37} | {r.AchievementPercent,6:F1}% | {r.Status}");
        }

        var contentSb = new StringBuilder();
        contentSb.AppendLine("BT");
        contentSb.AppendLine("/F1 9 Tf");
        var y = 760;
        foreach (var line in lines)
        {
            var safe = line.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
            contentSb.AppendLine($"1 0 0 1 36 {y} Tm ({safe}) Tj");
            y -= 13;
            if (y < 40) break;
        }
        contentSb.AppendLine("ET");
        var streamBytes = Encoding.ASCII.GetBytes(contentSb.ToString());

        using var ms = new MemoryStream();
        void WriteAscii(string text)
        {
            var b = Encoding.ASCII.GetBytes(text);
            ms.Write(b, 0, b.Length);
        }

        WriteAscii("%PDF-1.4\n");
        var offsets = new List<long> { 0 };

        void AddObject(int id, string body)
        {
            offsets.Add(ms.Position);
            WriteAscii($"{id} 0 obj\n{body}\nendobj\n");
        }

        AddObject(1, "<< /Type /Catalog /Pages 2 0 R >>");
        AddObject(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        AddObject(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>");
        AddObject(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>");

        offsets.Add(ms.Position);
        WriteAscii($"5 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n");
        ms.Write(streamBytes, 0, streamBytes.Length);
        WriteAscii("\nendstream\nendobj\n");

        var xrefPos = ms.Position;
        WriteAscii($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        for (int i = 1; i < offsets.Count; i++)
            WriteAscii($"{offsets[i]:D10} 00000 n \n");
        WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");
        return ms.ToArray();
    }
}

public sealed class GeminiAndStatisticalAiAdvisor(
    IConfiguration configuration,
    ILogger<GeminiAndStatisticalAiAdvisor> logger) : IAiPerformanceAdvisor
{
    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromSeconds(12) };

    public async Task<AiPerformanceInsightsDto> AnalyzeAsync(
        string? executiveContext,
        IReadOnlyList<KpiAnomalyDto> detectedAnomalies,
        IReadOnlyList<KpiForecastDto> forecasts,
        CancellationToken ct = default)
    {
        var fallback = BuildStatisticalInsights(executiveContext, detectedAnomalies, forecasts);
        var apiKey = configuration["Gemini:ApiKey"] ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            return fallback;

        try
        {
            var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={Uri.EscapeDataString(apiKey)}";
            var promptText =
                $"You are an enterprise Balanced Scorecard executive performance analyst. Context: {executiveContext}. " +
                $"Detected statistical KPI anomalies ({detectedAnomalies.Count}): {JsonSerializer.Serialize(detectedAnomalies.Take(8))}. " +
                $"Linear forecasts ({forecasts.Count}): {JsonSerializer.Serialize(forecasts.Take(8))}. " +
                "Return strict JSON with keys 'executiveSummary' (string, 2-3 sentences) and 'recommendedActions' (array of 3 concise actionable strings).";

            var body = new
            {
                contents = new[] { new { parts = new[] { new { text = promptText } } } },
                generationConfig = new { responseMimeType = "application/json" }
            };

            using var resp = await SharedHttpClient.PostAsJsonAsync(endpoint, body, ct);
            if (!resp.IsSuccessStatusCode)
                return fallback;

            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            if (string.IsNullOrWhiteSpace(text))
                return fallback;

            using var parsed = JsonDocument.Parse(text);
            var summary = parsed.RootElement.TryGetProperty("executiveSummary", out var sumEl)
                ? sumEl.GetString() ?? fallback.ExecutiveSummary
                : fallback.ExecutiveSummary;

            var actions = parsed.RootElement.TryGetProperty("recommendedActions", out var actEl) && actEl.ValueKind == JsonValueKind.Array
                ? actEl.EnumerateArray().Select(x => x.GetString()).Where(s => !string.IsNullOrWhiteSpace(s)).Cast<string>().ToList()
                : fallback.RecommendedActions.ToList();

            return new AiPerformanceInsightsDto("Gemini 2.5 Flash + Statistical Engine", summary, detectedAnomalies, forecasts, actions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Falling back to deterministic statistical BSC advisor because Gemini request could not complete.");
            return fallback;
        }
    }

    private static AiPerformanceInsightsDto BuildStatisticalInsights(
        string? executiveContext,
        IReadOnlyList<KpiAnomalyDto> anomalies,
        IReadOnlyList<KpiForecastDto> forecasts)
    {
        var avgProj = forecasts.Count == 0 ? 0m : Math.Round(forecasts.Average(f => f.ProjectedNextPeriodAchievement), 1);
        var declining = forecasts.Count(f => f.TrendDirection == "Declining");
        var highAnoms = anomalies.Count(a => a.Severity == "High");

        var summary = $"Statistical analysis ({executiveContext ?? "Enterprise"}) across {forecasts.Count} tracked KPIs projects a next-period average achievement of {avgProj:F1}%. " +
                      $"Detected {anomalies.Count} statistical/threshold anomalies ({highAnoms} high-severity) and {declining} KPIs trending downward.";

        var actions = new List<string>();
        if (highAnoms > 0)
            actions.Add($"Prioritize corrective action plans on {highAnoms} high-severity anomalous KPI(s) led by {anomalies.First(a => a.Severity == "High").KpiCode}.");
        if (declining > 0)
            actions.Add($"Review quarterly cascading target feasibility and initiative funding for {declining} declining KPI(s).");
        if (actions.Count == 0)
            actions.Add("All monitored KPIs are trending stable or improving; maintain cadence of quarterly actual-vs-target reviews and 4-perspective alignment checks.");

        actions.Add("Reconcile unaligned lower-tier objectives in the 8-Level Cascading Tree before next reporting period sign-off.");

        return new AiPerformanceInsightsDto("Deterministic Statistical Engine (Z-Score + Linear Regression)", summary, anomalies, forecasts, actions);
    }
}
