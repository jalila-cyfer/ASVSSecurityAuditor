using ASVSSecurityAuditor.Core.DTOs;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface ICodeScanReportStore
{
    Task<CodeScanReportDto> SaveAsync(CodeScanReportDto report);
    Task<IReadOnlyList<CodeScanReportSummaryDto>> GetSummariesAsync();
    Task<CodeScanReportDto?> GetByIdAsync(string reportId);
    Task<CodeScanReportDto?> GetLatestAsync();
}
