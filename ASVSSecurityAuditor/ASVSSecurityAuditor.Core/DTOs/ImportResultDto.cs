namespace ASVSSecurityAuditor.Core.DTOs;

public class ImportResultDto
{
    public bool Success { get; set; }
    public int ChaptersImported { get; set; }
    public int SectionsImported { get; set; }
    public int RequirementsImported { get; set; }
    public List<string> Errors { get; set; } = new();
}
