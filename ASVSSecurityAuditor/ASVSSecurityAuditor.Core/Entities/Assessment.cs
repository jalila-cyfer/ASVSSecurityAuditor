namespace ASVSSecurityAuditor.Core.Entities;

public class Assessment
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string UserId { get; set; } = string.Empty;

    public ICollection<AssessmentResult> Results { get; set; } = new List<AssessmentResult>();
}
