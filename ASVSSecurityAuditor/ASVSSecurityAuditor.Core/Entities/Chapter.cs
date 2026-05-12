namespace ASVSSecurityAuditor.Core.Entities;

public class Chapter
{
    public int Id { get; set; }
    public string ChapterId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Section> Sections { get; set; } = new List<Section>();
}
