namespace ASVSSecurityAuditor.Core.DTOs;

public static class CodeScanCoverageCalculator
{
    private static readonly IReadOnlyList<AsvsCategoryDefinition> Categories =
    [
        new("V1", "Architecture, conception et menace"),
        new("V2", "Authentification"),
        new("V3", "Gestion des sessions"),
        new("V4", "Contrôle d'accès"),
        new("V5", "Validation, sanitisation et encodage"),
        new("V6", "Cryptographie et secrets"),
        new("V7", "Erreurs et journalisation"),
        new("V8", "Protection des données"),
        new("V9", "Communications"),
        new("V10", "Code malveillant"),
        new("V11", "Logique métier"),
        new("V12", "Fichiers et ressources"),
        new("V13", "API et services web"),
        new("V14", "Configuration")
    ];

    public static IReadOnlyList<AsvsCategoryDefinition> GetCategoryDefinitions()
    {
        return Categories;
    }

    public static void ApplyAsvsCoverage(CodeScanReportDto report, IReadOnlyDictionary<string, int>? requirementTotals = null)
    {
        var findingsByCategory = report.Findings
            .Select(f => (Finding: f, Code: ResolveCategoryCode(f)))
            .GroupBy(item => item.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Finding).ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var finding in report.Findings)
        {
            var code = ResolveCategoryCode(finding);
            finding.CategoryCode = code;
            finding.CategoryName = Categories.FirstOrDefault(c => c.Code == code)?.Name ?? "ASVS";
        }

        report.CategoryScores = findingsByCategory.Select(group =>
        {
            var knownCategory = Categories.FirstOrDefault(c => c.Code.Equals(group.Key, StringComparison.OrdinalIgnoreCase));
            var categoryName = group.Value.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f.CategoryName))?.CategoryName
                ?? knownCategory?.Name
                ?? "ASVS";

            return new CodeScanCategoryScoreDto
            {
                Code = knownCategory?.Code ?? group.Key,
                CategoryName = categoryName,
                TotalCount = group.Value.Count,
                ValidCount = 0,
                NotValidCount = group.Value.Count,
                NeedsEvidenceCount = 0,
                FindingCount = group.Value.Count,
                CompliancePercentage = 0,
                AutomatedCoveragePercentage = 0
            };
        })
            .OrderBy(score => CategoryOrder(score.Code))
            .ThenBy(score => score.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string ResolveCategoryCode(CodeScanFindingDto finding)
    {
        if (!string.IsNullOrWhiteSpace(finding.CategoryCode))
        {
            return NormalizeCategoryCode(finding.CategoryCode);
        }

        var requirement = finding.AsvsRequirement;
        if (!string.IsNullOrWhiteSpace(requirement))
        {
            var code = requirement.Split('.', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(code))
            {
                return NormalizeCategoryCode(code);
            }
        }

        return "V14";
    }

    private static int CategoryOrder(string code)
    {
        var index = Categories.ToList().FindIndex(category => category.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : int.MaxValue;
    }

    private static string NormalizeCategoryCode(string code)
    {
        code = code.Trim().ToUpperInvariant();
        return code.StartsWith('V') ? code : $"V{code}";
    }
}

public sealed record AsvsCategoryDefinition(string Code, string Name);
