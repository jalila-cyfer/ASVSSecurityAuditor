using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.DTOs;

public class AssessmentDetailDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<RequirementResultDto> Results { get; set; } = new();
}

public class RequirementResultDto
{
    public int RequirementId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? Cwe { get; set; }
    public int Level { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public string ChapterName { get; set; } = string.Empty;
    public AssessmentStatus Status { get; set; }
    public string? Notes { get; set; }
    public int ChapterId { get; set; }
    public int SectionId { get; set; }
}
