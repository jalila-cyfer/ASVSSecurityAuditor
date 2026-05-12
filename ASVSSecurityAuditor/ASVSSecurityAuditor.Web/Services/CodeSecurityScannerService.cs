using System.Text;
using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Interfaces;

namespace ASVSSecurityAuditor.Web.Services;

public class CodeSecurityScannerService : ICodeSecurityScannerService
{
    private static readonly string[] AllowedExtensions =
    {
        ".cs", ".cshtml", ".js", ".ts", ".tsx", ".jsx", ".py", ".java", ".php", ".rb", ".go",
        ".sql", ".json", ".yml", ".yaml", ".config", ".xml", ".env", ".ps1", ".sh"
    };

    private static readonly string[] CodeExtensions =
    {
        ".cs", ".cshtml", ".js", ".ts", ".tsx", ".jsx", ".py", ".java", ".php", ".rb", ".go", ".sql"
    };

    private const int MaxBatchSize = 30_000;
    private const int MaxConcurrentBatches = 1;

    private readonly IAIExplanationService _aiService;
    private readonly IASVSRepository _asvsRepository;
    private readonly bool _isGeminiConfigured;

    public CodeSecurityScannerService(IAIExplanationService aiService, IASVSRepository asvsRepository)
    {
        _aiService = aiService;
        _asvsRepository = asvsRepository;
        _isGeminiConfigured = aiService is GeminiExplanationService { HasApiKey: true };
    }

    public async Task<CodeScanReportDto> ScanFilesAsync(IEnumerable<CodeScanInputFile> files, string targetName)
    {
        if (!_isGeminiConfigured)
        {
            throw new InvalidOperationException("Gemini:ApiKey doit être configuré pour lancer une analyse IA fiable.");
        }

        var report = new CodeScanReportDto { TargetName = targetName, ScannedAt = DateTime.UtcNow };

        var fileContents = new List<(string Path, string Content)>();
        foreach (var file in files)
        {
            if (!IsSupportedFile(file.FilePath)) continue;
            using var reader = new StreamReader(file.Content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: false);
            var content = await reader.ReadToEndAsync();
            fileContents.Add((file.FilePath, content));
        }

        var asvsRequirements = await LoadAsvsRequirementsAsync();
        await ScanAllAsync(report, fileContents, asvsRequirements);
        EnrichFindingEvidenceBlocks(report, fileContents);
        CodeScanCoverageCalculator.ApplyAsvsCoverage(report);
        return report;
    }

    private async Task<IReadOnlyList<CodeScanAsvsRequirementDto>> LoadAsvsRequirementsAsync()
    {
        var requirements = (await _asvsRepository.GetAllRequirementsAsync())
            .Where(requirement => !string.IsNullOrWhiteSpace(requirement.ItemCode)
                && !string.IsNullOrWhiteSpace(requirement.Description))
            .Select(requirement => new CodeScanAsvsRequirementDto
            {
                ItemCode = requirement.ItemCode.Trim(),
                Description = requirement.Description.Trim(),
                ChapterCode = requirement.Section?.Chapter?.ChapterId?.Trim() ?? string.Empty,
                ChapterName = requirement.Section?.Chapter?.Name?.Trim() ?? string.Empty,
                SectionCode = requirement.Section?.SectionId?.Trim() ?? string.Empty,
                SectionName = requirement.Section?.Name?.Trim() ?? string.Empty
            })
            .OrderBy(requirement => requirement.ItemCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (requirements.Count == 0)
        {
            throw new InvalidOperationException("Aucune exigence ASVS n'est disponible. Importez ou créez des exigences ASVS avant de lancer un scan IA.");
        }

        return requirements;
    }

    private static void EnrichFindingEvidenceBlocks(CodeScanReportDto report, List<(string Path, string Content)> files)
    {
        var contentByPath = files.ToDictionary(file => NormalizePath(file.Path), file => file.Content, StringComparer.OrdinalIgnoreCase);

        foreach (var finding in report.Findings)
        {
            if (finding.EvidenceLines.Count > 0)
            {
                continue;
            }

            var normalizedPath = NormalizePath(finding.FilePath);
            if (contentByPath.TryGetValue(normalizedPath, out var content))
            {
                finding.EvidenceLines = CodeScanEvidenceBuilder.Build(content, finding.LineNumber, contextLines: 2);
            }

            if (finding.EvidenceLines.Count == 0 && !string.IsNullOrWhiteSpace(finding.Evidence))
            {
                finding.EvidenceLines.Add(new CodeScanEvidenceLineDto
                {
                    LineNumber = finding.LineNumber,
                    Content = finding.Evidence,
                    IsProblemLine = true
                });
            }
        }
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/').TrimStart('/');
    }

    private async Task ScanAllAsync(CodeScanReportDto report, List<(string Path, string Content)> files, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        foreach (var (_, content) in files)
        {
            report.FilesScanned++;
            report.LinesScanned += content.Replace("\r\n", "\n").Split('\n').Length;
        }

        var prioritized = files
            .OrderByDescending(f => IsCodeFile(f.Path))
            .ThenBy(f => f.Content.Length)
            .ToList();

        var batches = CreateBatches(prioritized);
        var semaphore = new SemaphoreSlim(MaxConcurrentBatches);
        var tasks = batches.Select(batch => ProcessBatchAsync(report, batch, asvsRequirements, semaphore));
        await Task.WhenAll(tasks);
    }

    private async Task ProcessBatchAsync(CodeScanReportDto report, Dictionary<string, string> batch, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements, SemaphoreSlim semaphore)
    {
        await semaphore.WaitAsync();
        try
        {
            var findings = await _aiService.AnalyzeCodeBatchAsync(batch, asvsRequirements);
            lock (report.Findings)
            {
                foreach (var finding in findings)
                {
                    if (string.IsNullOrWhiteSpace(finding.FilePath))
                    {
                        finding.FilePath = batch.Keys.First();
                    }
                    report.Findings.Add(finding);
                }
            }
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static List<Dictionary<string, string>> CreateBatches(List<(string Path, string Content)> files)
    {
        var batches = new List<Dictionary<string, string>>();
        var currentBatch = new Dictionary<string, string>();
        var currentSize = 0;

        foreach (var (path, content) in files)
        {
            var lines = content.Replace("\r\n", "\n").Split('\n');
            var numberedContent = string.Join("\n", lines.Select((line, idx) => $"{idx + 1,5} | {line}"));

            if (currentSize + numberedContent.Length > MaxBatchSize && currentBatch.Count > 0)
            {
                batches.Add(currentBatch);
                currentBatch = new Dictionary<string, string>();
                currentSize = 0;
            }

            currentBatch[path] = numberedContent;
            currentSize += numberedContent.Length;
        }

        if (currentBatch.Count > 0)
        {
            batches.Add(currentBatch);
        }

        return batches;
    }

    private static bool IsSupportedFile(string path)
    {
        return AllowedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsCodeFile(string path)
    {
        return CodeExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

}
