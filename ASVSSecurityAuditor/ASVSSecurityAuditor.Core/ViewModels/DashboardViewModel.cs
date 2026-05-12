namespace ASVSSecurityAuditor.Core.ViewModels;

public class DashboardViewModel
{
    public int TotalRequirements { get; set; }
    public int TotalChapters { get; set; }
    public int TotalAssessments { get; set; }
    public int CompletedAssessments { get; set; }
    public double OverallCompliance { get; set; }
    public string RiskLevel { get; set; } = "N/A";
    public List<RecentAssessmentViewModel> RecentAssessments { get; set; } = new();
    public List<ChapterComplianceViewModel> ChapterCompliance { get; set; } = new();
}

public class RecentAssessmentViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public double CompliancePercentage { get; set; }
}

public class ChapterComplianceViewModel
{
    public string ChapterName { get; set; } = string.Empty;
    public double CompliancePercentage { get; set; }
    public int TotalRequirements { get; set; }
}
