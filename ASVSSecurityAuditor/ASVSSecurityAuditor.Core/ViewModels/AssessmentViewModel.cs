using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.ViewModels;

public class AssessmentEvaluateViewModel
{
    public int AssessmentId { get; set; }
    public string AssessmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<EvaluateChapterGroup> Chapters { get; set; } = new();
    public int TotalRequirements { get; set; }
    public int EvaluatedCount { get; set; }
    public double ProgressPercentage { get; set; }
}

public class EvaluateChapterGroup
{
    public string ChapterName { get; set; } = string.Empty;
    public List<EvaluateSectionGroup> Sections { get; set; } = new();
}

public class EvaluateSectionGroup
{
    public string SectionName { get; set; } = string.Empty;
    public List<EvaluateRequirementItem> Requirements { get; set; } = new();
}

public class EvaluateRequirementItem
{
    public int RequirementId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? Cwe { get; set; }
    public int Level { get; set; }
    public AssessmentStatus Status { get; set; }
    public string? Notes { get; set; }
}
