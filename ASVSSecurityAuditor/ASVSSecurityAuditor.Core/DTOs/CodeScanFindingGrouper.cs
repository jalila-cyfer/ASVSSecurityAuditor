namespace ASVSSecurityAuditor.Core.DTOs;

public static class CodeScanFindingGrouper
{
    public static IReadOnlyList<CodeScanFindingGroupDto> GroupByAsvsCategory(CodeScanReportDto report)
    {
        var categoryOrder = CodeScanCoverageCalculator.GetCategoryDefinitions()
            .Select((category, index) => new { category.Code, Index = index })
            .ToDictionary(item => item.Code, item => item.Index, StringComparer.OrdinalIgnoreCase);

        var scoreByCategory = report.CategoryScores
            .GroupBy(score => NormalizeCategoryCode(score.Code), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        return report.Findings
            .GroupBy(finding => NormalizeCategoryCode(string.IsNullOrWhiteSpace(finding.CategoryCode) ? finding.AsvsRequirement : finding.CategoryCode), StringComparer.OrdinalIgnoreCase)
            .Select(group => BuildGroup(group.Key, group.ToList(), scoreByCategory))
            .OrderBy(group => categoryOrder.TryGetValue(group.CategoryCode, out var order) ? order : int.MaxValue)
            .ThenBy(group => group.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static CodeScanFindingGroupDto BuildGroup(string categoryCode, List<CodeScanFindingDto> findings, IReadOnlyDictionary<string, CodeScanCategoryScoreDto> scoreByCategory)
    {
        scoreByCategory.TryGetValue(categoryCode, out var score);

        return new CodeScanFindingGroupDto
        {
            CategoryCode = categoryCode,
            CategoryName = score?.CategoryName ?? findings.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f.CategoryName))?.CategoryName ?? "ASVS",
            TotalControls = score?.TotalCount ?? 0,
            ValidCount = score?.ValidCount ?? 0,
            NotValidCount = score?.NotValidCount ?? findings.Count,
            NeedsEvidenceCount = score?.NeedsEvidenceCount ?? 0,
            CompliancePercentage = score?.CompliancePercentage ?? 0,
            Findings = findings
                .OrderByDescending(f => SeverityWeight(f.Severity))
                .ThenBy(f => f.FilePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(f => f.LineNumber)
                .ToList()
        };
    }

    private static string NormalizeCategoryCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return "V14";
        }

        var firstPart = code.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "V14";
        firstPart = firstPart.ToUpperInvariant();
        return firstPart.StartsWith('V') ? firstPart : $"V{firstPart}";
    }

    private static int SeverityWeight(string severity)
    {
        return severity switch
        {
            "Critical" => 4,
            "High" => 3,
            "Medium" => 2,
            "Low" => 1,
            _ => 0
        };
    }
}
