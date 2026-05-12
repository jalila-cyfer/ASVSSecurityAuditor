namespace ASVSSecurityAuditor.Core.ViewModels;

public class ChecklistViewModel
{
    public List<ChapterViewModel> Chapters { get; set; } = new();
    public string? SearchTerm { get; set; }
    public int? FilterLevel { get; set; }
}

public class ChapterViewModel
{
    public int Id { get; set; }
    public string ChapterId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<SectionViewModel> Sections { get; set; } = new();
}

public class SectionViewModel
{
    public int Id { get; set; }
    public string SectionId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<RequirementViewModel> Requirements { get; set; } = new();
}

public class RequirementViewModel
{
    public int Id { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? Cwe { get; set; }
    public int Level { get; set; }
}
