namespace ASVSSecurityAuditor.Core.DTOs;

public class CodeScanCategoryScoreDto
{
    public string Code { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int ValidCount { get; set; }
    public int NotValidCount { get; set; }
    public int NeedsEvidenceCount { get; set; }
    public int FindingCount { get; set; }
    public double CompliancePercentage { get; set; }
    public double AutomatedCoveragePercentage { get; set; }
}
