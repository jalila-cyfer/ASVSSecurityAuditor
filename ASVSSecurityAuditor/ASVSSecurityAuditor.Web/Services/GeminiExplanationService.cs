using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Interfaces;
using Microsoft.Extensions.Configuration;

namespace ASVSSecurityAuditor.Web.Services;

public class GeminiExplanationService : IAIExplanationService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;

    private const int MaxRequestAttempts = 5;
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(60);

    public bool HasApiKey => !string.IsNullOrEmpty(_apiKey);

    public GeminiExplanationService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _apiKey = configuration["Gemini:ApiKey"] ?? "";
        _model = configuration["Gemini:Model"] ?? "gemini-2.0-flash";
    }

    public async Task<string> GetExplanationAsync(string itemCode, string description)
    {
        EnsureConfigured();
        var systemInstruction = @"Tu es un expert OWASP ASVS (Application Security Verification Standard).
Quand une exigence ASVS t'est fournie, réponds en français avec une explication claire et structurée qui inclut :
1. Ce que l'exigence signifie en langage simple
2. Pourquoi elle est importante pour la sécurité applicative
3. Comment l'implémenter concrètement
4. Les pièges fréquents à éviter
Reste concis mais complet (2 à 3 paragraphes).";

        var requestBody = new
        {
            system_instruction = new { parts = new[] { new { text = systemInstruction } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = $"Explique l'exigence ASVS {itemCode} : {description}" } }
                }
            },
            generationConfig = new
            {
                maxOutputTokens = 700
            }
        };

        return await SendGeminiRequestAsync(requestBody);
    }

    public async Task<string> GetCodeRemediationAsync(string title, string language, string evidence, string asvsRequirement)
    {
        EnsureConfigured();
        var systemInstruction = @"Tu es un expert AppSec. Réponds en français. Propose une remédiation courte, concrète et adaptée au langage. Donne les étapes de correction et un mini-exemple sécurisé. Ne répète pas inutilement le code vulnérable.";

        var userMessage = $"""
                Constat de sécurité : {title}
                Langage ou framework : {language}
                Extrait détecté : {evidence}
                Exigence OWASP ASVS liée : {asvsRequirement}
                """;

        var requestBody = new
        {
            system_instruction = new { parts = new[] { new { text = systemInstruction } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userMessage } }
                }
            },
            generationConfig = new
            {
                maxOutputTokens = 500
            }
        };

        return await SendGeminiRequestAsync(requestBody);
    }

    public async Task<List<CodeScanFindingDto>> AnalyzeCodeAsync(string filePath, string content, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        EnsureConfigured();
        EnsureAsvsRequirements(asvsRequirements);

        var systemInstruction = @"Tu es un expert en sécurité applicative (AppSec). Analyse le code source fourni et identifie TOUTES les vulnérabilités de sécurité réelles. Ignore les faux positifs (tests, commentaires, chaînes littérales non sensibles, exemples dans de la documentation).

Tu dois mapper chaque vulnérabilité à une exigence parmi les Exigences ASVS autorisées fournies par l'application. Le champ asvsRequirement doit être exactement un itemCode de cette liste. Ne crée jamais de code ASVS absent de la liste.

Réponds UNIQUEMENT en JSON valide, sans markdown, sans commentaires. Format exact :
[
  {
    ""ruleId"": ""SECXXX"",
    ""title"": ""Nom court de la vulnérabilité"",
    ""severity"": ""Critical|High|Medium|Low"",
    ""lineNumber"": 42,
    ""evidence"": ""la ligne ou bloc de code concerné"",
    ""description"": ""Description claire de la vulnérabilité et de son impact"",
    ""remediation"": ""Étapes concrètes pour corriger"",
    ""secureCodeExample"": ""Mini-exemple de code sécurisé adapté au langage"",
    ""asvsChapter"": ""VX - Nom du chapitre ASVS"",
    ""asvsRequirement"": ""VX.Y"",
    ""cwe"": ""CWE-XXX""
  }
]

Si aucune vulnérabilité réelle n'est trouvée, retourne : []
Réponds en français pour les champs title, description et remediation.";

        var requestBody = new
        {
            system_instruction = new { parts = new[] { new { text = systemInstruction } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new
                        {
                            text = $"Exigences ASVS autorisées :\n{BuildAsvsCatalog(asvsRequirements)}\n\nFichier : {filePath}\n\n```\n{content}\n```"
                        }
                    }
                }
            },
            generationConfig = new
            {
                maxOutputTokens = 4096,
                temperature = 0.1,
                responseMimeType = "application/json"
            }
        };

        var rawResponse = await SendGeminiRequestAsync(requestBody);
        return ParseFindings(filePath, rawResponse, asvsRequirements);
    }

    public async Task<List<CodeScanFindingDto>> AnalyzeCodeBatchAsync(Dictionary<string, string> files, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        EnsureConfigured();
        EnsureAsvsRequirements(asvsRequirements);
        if (files.Count == 0)
        {
            return new List<CodeScanFindingDto>();
        }

        var systemInstruction = @"Tu es un expert en sécurité applicative (AppSec). Plusieurs fichiers source te sont fournis. Analyse CHAQUE fichier et identifie TOUTES les vulnérabilités de sécurité réelles. Ignore les faux positifs (tests, commentaires, chaînes littérales non sensibles, exemples dans de la documentation).

Tu dois mapper chaque vulnérabilité à une exigence parmi les Exigences ASVS autorisées fournies par l'application. Le champ asvsRequirement doit être exactement un itemCode de cette liste. Ne crée jamais de code ASVS absent de la liste.

Réponds UNIQUEMENT en JSON valide, sans markdown, sans commentaires. Format exact :
[
  {
    ""filePath"": ""chemin/du/fichier.cs"",
    ""ruleId"": ""SECXXX"",
    ""title"": ""Nom court de la vulnérabilité"",
    ""severity"": ""Critical|High|Medium|Low"",
    ""lineNumber"": 42,
    ""evidence"": ""la ligne ou bloc de code concerné"",
    ""description"": ""Description claire de la vulnérabilité et de son impact"",
    ""remediation"": ""Étapes concrètes pour corriger"",
    ""secureCodeExample"": ""Mini-exemple de code sécurisé adapté au langage"",
    ""asvsChapter"": ""VX - Nom du chapitre ASVS"",
    ""asvsRequirement"": ""VX.Y"",
    ""cwe"": ""CWE-XXX""
  }
]

Si aucune vulnérabilité réelle n'est trouvée dans aucun fichier, retourne : []
Réponds en français pour les champs title, description et remediation.";

        var codeBlocks = new StringBuilder();
        foreach (var (filePath, content) in files)
        {
            codeBlocks.AppendLine($"""
                ========== FICHIER : {filePath} ==========
                ```
                {content}
                ```

                """);
        }

        var requestBody = new
        {
            system_instruction = new { parts = new[] { new { text = systemInstruction } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = $"Exigences ASVS autorisées :\n{BuildAsvsCatalog(asvsRequirements)}\n\nFichiers à analyser :\n{codeBlocks}" } }
                }
            },
            generationConfig = new
            {
                maxOutputTokens = 8192,
                temperature = 0.1,
                responseMimeType = "application/json"
            }
        };

        var rawResponse = await SendGeminiRequestAsync(requestBody);
        return ParseFindingsBatch(rawResponse, asvsRequirements);
    }

    private static List<CodeScanFindingDto> ParseFindings(string filePath, string rawJson, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        var findings = new List<CodeScanFindingDto>();

        try
        {
            var json = StripMarkdownFence(rawJson);

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("La réponse Gemini ne contient pas un tableau JSON de constats.");
            }

            foreach (var item in root.EnumerateArray())
            {
                var finding = new CodeScanFindingDto
                {
                    FilePath = filePath,
                    RuleId = GetRequiredString(item, "ruleId"),
                    Title = GetRequiredString(item, "title"),
                    Severity = MapSeverity(GetRequiredString(item, "severity")),
                    LineNumber = GetRequiredInt(item, "lineNumber"),
                    Evidence = GetRequiredString(item, "evidence"),
                    Description = GetRequiredString(item, "description"),
                    Remediation = GetRequiredString(item, "remediation"),
                    SecureCodeExample = GetRequiredString(item, "secureCodeExample"),
                    AsvsChapter = GetRequiredString(item, "asvsChapter"),
                    AsvsRequirement = GetRequiredString(item, "asvsRequirement"),
                    Cwe = GetRequiredString(item, "cwe")
                };

                if (ValidateFinding(finding) && ValidateFindingAsvsRequirement(finding, asvsRequirements))
                {
                    ApplyAsvsMetadata(finding, asvsRequirements);
                    findings.Add(finding);
                }
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("La réponse Gemini n'est pas un JSON de constats valide.", ex);
        }

        return findings;
    }

    private static List<CodeScanFindingDto> ParseFindingsBatch(string rawJson, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        var findings = new List<CodeScanFindingDto>();

        try
        {
            var json = StripMarkdownFence(rawJson);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("La réponse Gemini ne contient pas un tableau JSON de constats.");
            }

            foreach (var item in root.EnumerateArray())
            {
                var finding = new CodeScanFindingDto
                {
                    FilePath = GetRequiredString(item, "filePath"),
                    RuleId = GetRequiredString(item, "ruleId"),
                    Title = GetRequiredString(item, "title"),
                    Severity = MapSeverity(GetRequiredString(item, "severity")),
                    LineNumber = GetRequiredInt(item, "lineNumber"),
                    Evidence = GetRequiredString(item, "evidence"),
                    Description = GetRequiredString(item, "description"),
                    Remediation = GetRequiredString(item, "remediation"),
                    SecureCodeExample = GetRequiredString(item, "secureCodeExample"),
                    AsvsChapter = GetRequiredString(item, "asvsChapter"),
                    AsvsRequirement = GetRequiredString(item, "asvsRequirement"),
                    Cwe = GetRequiredString(item, "cwe")
                };

                if (ValidateFinding(finding) && ValidateFindingAsvsRequirement(finding, asvsRequirements))
                {
                    ApplyAsvsMetadata(finding, asvsRequirements);
                    findings.Add(finding);
                }
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("La réponse Gemini n'est pas un JSON de constats valide.", ex);
        }

        return findings;
    }

    private static string StripMarkdownFence(string raw)
    {
        var json = raw.Trim();
        if (json.StartsWith("```"))
        {
            var firstNewline = json.IndexOf('\n');
            if (firstNewline >= 0)
            {
                json = json[(firstNewline + 1)..];
            }
            if (json.EndsWith("```"))
            {
                json = json[..^3];
            }
            json = json.Trim();
        }
        return json;
    }

    private static string BuildAsvsCatalog(IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        var builder = new StringBuilder();
        foreach (var requirement in asvsRequirements)
        {
            var chapter = string.IsNullOrWhiteSpace(requirement.ChapterName)
                ? requirement.ChapterCode
                : $"{requirement.ChapterCode} {requirement.ChapterName}".Trim();
            var section = string.IsNullOrWhiteSpace(requirement.SectionName)
                ? requirement.SectionCode
                : $"{requirement.SectionCode} {requirement.SectionName}".Trim();

            builder.Append("- ")
                .Append(requirement.ItemCode)
                .Append(" | ")
                .Append(chapter)
                .Append(" | ")
                .Append(section)
                .Append(" | ")
                .AppendLine(CompactText(requirement.Description, 260));
        }

        return builder.ToString();
    }

    private static string CompactText(string value, int maxLength)
    {
        var compact = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return compact.Length <= maxLength ? compact : compact[..maxLength];
    }

    private static string GetRequiredString(JsonElement element, string property)
    {
        if (element.TryGetProperty(property, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            var value = prop.GetString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        throw new InvalidOperationException($"La réponse Gemini ne renseigne pas le champ obligatoire '{property}'.");
    }

    private static int GetRequiredInt(JsonElement element, string property)
    {
        if (element.TryGetProperty(property, out var prop) && prop.ValueKind == JsonValueKind.Number)
        {
            return prop.GetInt32();
        }

        throw new InvalidOperationException($"La réponse Gemini ne renseigne pas le champ numérique obligatoire '{property}'.");
    }

    private static bool ValidateFinding(CodeScanFindingDto finding)
    {
        return !string.IsNullOrWhiteSpace(finding.FilePath)
            && !string.IsNullOrWhiteSpace(finding.RuleId)
            && !string.IsNullOrWhiteSpace(finding.Title)
            && !string.IsNullOrWhiteSpace(finding.Description)
            && !string.IsNullOrWhiteSpace(finding.Remediation)
            && !string.IsNullOrWhiteSpace(finding.Evidence)
            && !string.IsNullOrWhiteSpace(finding.AsvsRequirement)
            && finding.LineNumber > 0;
    }

    private static bool ValidateFindingAsvsRequirement(CodeScanFindingDto finding, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        if (asvsRequirements.Any(requirement => requirement.ItemCode.Equals(finding.AsvsRequirement, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        throw new InvalidOperationException($"Gemini a retourné l'exigence ASVS '{finding.AsvsRequirement}', absente des données ASVS importées.");
    }

    private static void ApplyAsvsMetadata(CodeScanFindingDto finding, IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        var requirement = asvsRequirements.First(r => r.ItemCode.Equals(finding.AsvsRequirement, StringComparison.OrdinalIgnoreCase));
        finding.AsvsRequirement = requirement.ItemCode;
        finding.CategoryCode = ResolveCategoryCode(requirement);
        finding.CategoryName = requirement.ChapterName;

        if (!string.IsNullOrWhiteSpace(requirement.ChapterCode))
        {
            finding.AsvsChapter = string.IsNullOrWhiteSpace(requirement.ChapterName)
                ? requirement.ChapterCode
                : $"{requirement.ChapterCode} - {requirement.ChapterName}";
        }
    }

    private static string ResolveCategoryCode(CodeScanAsvsRequirementDto requirement)
    {
        if (!string.IsNullOrWhiteSpace(requirement.ChapterCode))
        {
            return NormalizeCategoryCode(requirement.ChapterCode);
        }

        var firstRequirementPart = requirement.ItemCode.Split('.', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(firstRequirementPart) ? "V14" : NormalizeCategoryCode(firstRequirementPart);
    }

    private static string NormalizeCategoryCode(string code)
    {
        code = code.Trim().ToUpperInvariant();
        return code.StartsWith('V') ? code : $"V{code}";
    }

    private static void EnsureAsvsRequirements(IReadOnlyCollection<CodeScanAsvsRequirementDto> asvsRequirements)
    {
        if (asvsRequirements.Count == 0)
        {
            throw new InvalidOperationException("Aucune exigence ASVS n'est disponible pour guider l'analyse Gemini.");
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            throw new InvalidOperationException("Gemini:ApiKey doit être configuré pour utiliser les fonctionnalités IA.");
        }
    }

    private static string MapSeverity(string severity)
    {
        return severity.ToLowerInvariant() switch
        {
            "critical" => "Critical",
            "high" => "High",
            "medium" => "Medium",
            "low" => "Low",
            _ => throw new InvalidOperationException($"La sévérité Gemini '{severity}' n'est pas valide.")
        };
    }

    private async Task<string> SendGeminiRequestAsync(object requestBody)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}";
        var json = JsonSerializer.Serialize(requestBody);

        for (var attempt = 1; attempt <= MaxRequestAttempts; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            using var response = await _httpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadFromJsonAsync<JsonElement>();
                return ExtractResponseText(responseJson);
            }

            var details = await response.Content.ReadAsStringAsync();
            if (IsRetryable(response.StatusCode) && attempt < MaxRequestAttempts)
            {
                await Task.Delay(GetRetryDelay(response, details, attempt));
                continue;
            }

            throw new InvalidOperationException(BuildGeminiFailureMessage(response.StatusCode, details));
        }

        throw new InvalidOperationException("Gemini n'a pas répondu après plusieurs tentatives.");
    }

    private static bool IsRetryable(HttpStatusCode statusCode)
    {
        return statusCode is HttpStatusCode.TooManyRequests
            or HttpStatusCode.RequestTimeout
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, string details, int attempt)
    {
        if (response.Headers.RetryAfter?.Delta is { } delta)
        {
            return ClampDelay(delta);
        }

        if (response.Headers.RetryAfter?.Date is { } retryAt)
        {
            return ClampDelay(retryAt - DateTimeOffset.UtcNow);
        }

        if (TryGetGoogleRetryDelay(details, out var googleDelay))
        {
            return ClampDelay(googleDelay);
        }

        var exponentialSeconds = InitialRetryDelay.TotalSeconds * Math.Pow(2, attempt - 1);
        return ClampDelay(TimeSpan.FromSeconds(exponentialSeconds));
    }

    private static bool TryGetGoogleRetryDelay(string details, out TimeSpan delay)
    {
        delay = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(details))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(details);
            if (!doc.RootElement.TryGetProperty("error", out var error)
                || !error.TryGetProperty("details", out var detailItems)
                || detailItems.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (var item in detailItems.EnumerateArray())
            {
                if (!item.TryGetProperty("retryDelay", out var retryDelay)
                    || retryDelay.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var value = retryDelay.GetString();
                if (TryParseGoogleDuration(value, out delay))
                {
                    return true;
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static bool TryParseGoogleDuration(string? value, out TimeSpan delay)
    {
        delay = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(value) || !value.EndsWith('s'))
        {
            return false;
        }

        var secondsText = value[..^1];
        if (!double.TryParse(secondsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
        {
            return false;
        }

        delay = TimeSpan.FromSeconds(seconds);
        return true;
    }

    private static TimeSpan ClampDelay(TimeSpan delay)
    {
        if (delay < InitialRetryDelay)
        {
            return InitialRetryDelay;
        }

        return delay > MaxRetryDelay ? MaxRetryDelay : delay;
    }

    private static string BuildGeminiFailureMessage(HttpStatusCode statusCode, string details)
    {
        if (statusCode == HttpStatusCode.TooManyRequests)
        {
            return "Gemini a refusé l'analyse pour limite de débit ou quota dépassé. Réessayez plus tard, réduisez le nombre de fichiers envoyés ou utilisez une clé avec un quota plus élevé.";
        }

        var message = $"Gemini a retourné une erreur HTTP {(int)statusCode} ({statusCode}).";
        return string.IsNullOrWhiteSpace(details) ? message : $"{message} {TrimDetails(details)}";
    }

    private static string TrimDetails(string details)
    {
        return details.Length <= 500 ? details : details[..500];
    }

    private static string ExtractResponseText(JsonElement responseJson)
    {
        if (responseJson.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
        {
            foreach (var candidate in candidates.EnumerateArray())
            {
                if (!candidate.TryGetProperty("content", out var content)) continue;
                if (!content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array) continue;

                var builder = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    {
                        builder.AppendLine(text.GetString());
                    }
                }

                var result = builder.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(result))
                {
                    return result;
                }
            }
        }

        throw new InvalidOperationException("Gemini n'a retourné aucun texte exploitable.");
    }
}
