namespace ASVSSecurityAuditor.Core.Entities;

public class Section
{
    public int Id { get; set; }
    public string SectionId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int ChapterId { get; set; }
    public int SortOrder { get; set; }

    public Chapter Chapter { get; set; } = null!;
    public ICollection<ASVSRequirement> Requirements { get; set; } = new List<ASVSRequirement>();
}
