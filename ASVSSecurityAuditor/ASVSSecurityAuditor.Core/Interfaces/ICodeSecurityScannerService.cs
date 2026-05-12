using ASVSSecurityAuditor.Core.DTOs;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface ICodeSecurityScannerService
{
    Task<CodeScanReportDto> ScanFilesAsync(IEnumerable<CodeScanInputFile> files, string targetName);
}

public class CodeScanInputFile
{
    public string FilePath { get; set; } = string.Empty;
    public Stream Content { get; set; } = Stream.Null;
}
