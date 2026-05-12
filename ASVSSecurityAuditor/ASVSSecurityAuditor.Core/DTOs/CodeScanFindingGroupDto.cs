namespace ASVSSecurityAuditor.Core.DTOs;

public class CodeScanFindingGroupDto
{
    public string CategoryCode { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int TotalControls { get; set; }
    public int ValidCount { get; set; }
    public int NotValidCount { get; set; }
    public int NeedsEvidenceCount { get; set; }
    public double CompliancePercentage { get; set; }
    public List<CodeScanFindingDto> Findings { get; set; } = new();

    public int CriticalCount => Findings.Count(f => f.Severity == "Critical");
    public int HighCount => Findings.Count(f => f.Severity == "High");
    public int MediumCount => Findings.Count(f => f.Severity == "Medium");
    public int LowCount => Findings.Count(f => f.Severity == "Low");
}
