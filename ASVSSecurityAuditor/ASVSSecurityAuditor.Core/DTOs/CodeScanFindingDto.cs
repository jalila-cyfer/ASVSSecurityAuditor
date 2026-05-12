namespace ASVSSecurityAuditor.Core.DTOs;

public class CodeScanFindingDto
{
    public string RuleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Severity { get; set; } = "Medium";
    public string FilePath { get; set; } = string.Empty;
    public int LineNumber { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public List<CodeScanEvidenceLineDto> EvidenceLines { get; set; } = new();
    public string Description { get; set; } = string.Empty;
    public string Remediation { get; set; } = string.Empty;
    public string SecureCodeExample { get; set; } = string.Empty;
    public string AsvsChapter { get; set; } = string.Empty;
    public string AsvsRequirement { get; set; } = string.Empty;
    public string CategoryCode { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string Cwe { get; set; } = string.Empty;
}
