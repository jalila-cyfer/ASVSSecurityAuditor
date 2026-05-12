using ASVSSecurityAuditor.Core.Entities;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface IASVSRepository
{
    Task<IEnumerable<Chapter>> GetAllChaptersAsync();
    Task<IEnumerable<Section>> GetAllSectionsAsync();
    Task<Chapter?> GetChapterByIdAsync(int id);
    Task<IEnumerable<Section>> GetSectionsByChapterAsync(int chapterId);
    Task<Section?> GetSectionByIdAsync(int id);
    Task<IEnumerable<ASVSRequirement>> GetRequirementsBySectionAsync(int sectionId);
    Task<ASVSRequirement?> GetRequirementByIdAsync(int id);
    Task<IEnumerable<ASVSRequirement>> GetAllRequirementsAsync();
    Task<ASVSRequirement> CreateRequirementAsync(ASVSRequirement requirement);
    Task<ASVSRequirement> UpdateRequirementAsync(ASVSRequirement requirement);
    Task DeleteRequirementAsync(int id);
    Task BulkInsertChaptersAsync(IEnumerable<Chapter> chapters);
    Task<int> GetRequirementCountAsync();
    Task ClearAllDataAsync();
}
