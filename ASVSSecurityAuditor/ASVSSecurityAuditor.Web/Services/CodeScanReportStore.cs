using System.Text.Json;
using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Interfaces;

namespace ASVSSecurityAuditor.Web.Services;

public class CodeScanReportStore : ICodeScanReportStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _reportsPath;

    public CodeScanReportStore(IWebHostEnvironment environment)
    {
        _reportsPath = Path.Combine(environment.ContentRootPath, "App_Data", "CodeScanReports");
    }

    public async Task<CodeScanReportDto> SaveAsync(CodeScanReportDto report)
    {
        Directory.CreateDirectory(_reportsPath);

        report.ReportId = string.IsNullOrWhiteSpace(report.ReportId)
            ? $"scan-{DateTime.UtcNow:yyyyMMddHHmmssfff}"
            : SanitizeReportId(report.ReportId);

        RedactSensitiveEvidence(report);

        var path = GetReportPath(report.ReportId);
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, report, JsonOptions);
        return report;
    }

    public async Task<IReadOnlyList<CodeScanReportSummaryDto>> GetSummariesAsync()
    {
        Directory.CreateDirectory(_reportsPath);
        var reports = new List<CodeScanReportSummaryDto>();

        foreach (var file in Directory.EnumerateFiles(_reportsPath, "*.json"))
        {
            var report = await ReadReportAsync(file);
            if (report == null)
            {
                continue;
            }

            reports.Add(ToSummary(report));
        }

        return reports.OrderByDescending(r => r.ScannedAt).ToList();
    }

    public async Task<CodeScanReportDto?> GetByIdAsync(string reportId)
    {
        var sanitized = SanitizeReportId(reportId);
        var path = GetReportPath(sanitized);
        return File.Exists(path) ? await ReadReportAsync(path) : null;
    }

    public async Task<CodeScanReportDto?> GetLatestAsync()
    {
        var summaries = await GetSummariesAsync();
        return summaries.Count == 0 ? null : await GetByIdAsync(summaries[0].ReportId);
    }

    private string GetReportPath(string reportId)
    {
        return Path.Combine(_reportsPath, $"{SanitizeReportId(reportId)}.json");
    }

    private static async Task<CodeScanReportDto?> ReadReportAsync(string path)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<CodeScanReportDto>(stream, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static CodeScanReportSummaryDto ToSummary(CodeScanReportDto report)
    {
        return new CodeScanReportSummaryDto
        {
            ReportId = report.ReportId,
            TargetName = report.TargetName,
            ScannedAt = report.ScannedAt,
            FilesScanned = report.FilesScanned,
            LinesScanned = report.LinesScanned,
            FindingsCount = report.Findings.Count,
            SecurityScore = report.SecurityScore,
            RiskLevel = report.RiskLevel
        };
    }

    private static string SanitizeReportId(string reportId)
    {
        if (string.IsNullOrWhiteSpace(reportId))
        {
            return $"scan-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        }

        var safe = new string(reportId.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return string.IsNullOrWhiteSpace(safe) ? $"scan-{DateTime.UtcNow:yyyyMMddHHmmssfff}" : safe;
    }

    private static void RedactSensitiveEvidence(CodeScanReportDto report)
    {
        foreach (var finding in report.Findings)
        {
            if (finding.RuleId.Equals("SEC001", StringComparison.OrdinalIgnoreCase))
            {
                finding.Evidence = RedactSecretValue(finding.Evidence);
                foreach (var line in finding.EvidenceLines)
                {
                    if (line.IsProblemLine)
                    {
                        line.Content = RedactSecretValue(line.Content);
                    }
                }
            }
        }
    }

    private static string RedactSecretValue(string evidence)
    {
        var separators = new[] { '=', ':' };
        var separatorIndex = evidence.IndexOfAny(separators);
        if (separatorIndex < 0)
        {
            return evidence;
        }

        return evidence[..(separatorIndex + 1)] + " \"[REDACTED]\"";
    }
}
