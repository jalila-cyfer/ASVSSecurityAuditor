using ASVSSecurityAuditor.Core.DTOs;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface IImportService
{
    Task<ImportResultDto> ImportFromCsvAsync(Stream fileStream);
    Task<ImportResultDto> ImportFromXlsxAsync(Stream fileStream);
}
