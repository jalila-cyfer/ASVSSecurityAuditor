using ASVSSecurityAuditor.Core.DTOs;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface IAIExplanationService
{
    Task<string> GetExplanationAsync(string itemCode, string description);
    Task<string> GetCodeRemediationAsync(string title, string language, string evidence, string asvsRequirement);
    Task<List<CodeScanFindingDto>> AnalyzeCodeAsync(string filePath, string content, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements);
    Task<List<CodeScanFindingDto>> AnalyzeCodeBatchAsync(Dictionary<string, string> files, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements);
}
