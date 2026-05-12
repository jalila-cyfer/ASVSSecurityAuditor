namespace ASVSSecurityAuditor.Core.DTOs;

public class CodeScanReportDto
{
    public string ReportId { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public DateTime ScannedAt { get; set; } = DateTime.UtcNow;
    public int FilesScanned { get; set; }
    public int LinesScanned { get; set; }
    public List<CodeScanFindingDto> Findings { get; set; } = new();
    public List<CodeScanCategoryScoreDto> CategoryScores { get; set; } = new();

    public int TotalAsvsControls => CategoryScores.Sum(c => c.TotalCount);
    public int TotalValidControls => CategoryScores.Sum(c => c.ValidCount);
    public int TotalNotValidControls => CategoryScores.Sum(c => c.NotValidCount);
    public int TotalNeedsEvidenceControls => CategoryScores.Sum(c => c.NeedsEvidenceCount);
    public int TotalAutomatedControls => TotalValidControls + TotalNotValidControls;
    public double AsvsCompliancePercentage => TotalAsvsControls > 0 ? Math.Round((double)TotalValidControls / TotalAsvsControls * 100, 1) : 0;
    public double AutomatedCoveragePercentage => TotalAsvsControls > 0 ? Math.Round((double)TotalAutomatedControls / TotalAsvsControls * 100, 1) : 0;

    public int CriticalCount => Findings.Count(f => f.Severity == "Critical");
    public int HighCount => Findings.Count(f => f.Severity == "High");
    public int MediumCount => Findings.Count(f => f.Severity == "Medium");
    public int LowCount => Findings.Count(f => f.Severity == "Low");
    public int SecurityScore => Math.Max(0, 100 - CriticalCount * 25 - HighCount * 15 - MediumCount * 7 - LowCount * 3);
    public string RiskLevel => SecurityScore switch
    {
        < 40 => "Critique",
        < 60 => "Élevé",
        < 80 => "Moyen",
        < 95 => "Faible",
        _ => "Minimal"
    };
}
