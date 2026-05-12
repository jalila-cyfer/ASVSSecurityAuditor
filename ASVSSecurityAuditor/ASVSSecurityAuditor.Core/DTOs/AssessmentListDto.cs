using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.DTOs;

public class AssessmentListDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int TotalRequirements { get; set; }
    public int EvaluatedCount { get; set; }
    public double CompliancePercentage { get; set; }
}
