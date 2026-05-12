using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.Entities;

public class AssessmentResult
{
    public int Id { get; set; }
    public int AssessmentId { get; set; }
    public int ASVSRequirementId { get; set; }
    public AssessmentStatus Status { get; set; } = AssessmentStatus.Pending;
    public string? Notes { get; set; }
    public DateTime? EvaluatedAt { get; set; }
    public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

    public Assessment Assessment { get; set; } = null!;
    public ASVSRequirement Requirement { get; set; } = null!;
}
