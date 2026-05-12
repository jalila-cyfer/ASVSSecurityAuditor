namespace ASVSSecurityAuditor.Core.DTOs;

public class CodeScanReportSummaryDto
{
    public string ReportId { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public DateTime ScannedAt { get; set; }
    public int FilesScanned { get; set; }
    public int LinesScanned { get; set; }
    public int FindingsCount { get; set; }
    public int SecurityScore { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
}
