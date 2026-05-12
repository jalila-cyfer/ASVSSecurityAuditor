namespace ASVSSecurityAuditor.Core.DTOs;

public class CodeScanEvidenceLineDto
{
    public int LineNumber { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool IsProblemLine { get; set; }
}
