using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.Entities;

public class ASVSRequirement
{
    public int Id { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? Cwe { get; set; }
    public int Level { get; set; }
    public int SectionId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Section Section { get; set; } = null!;
    public ICollection<AssessmentResult> AssessmentResults { get; set; } = new List<AssessmentResult>();
}
