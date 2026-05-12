using System.Text;
using System.Text.RegularExpressions;
using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Entities;
using ASVSSecurityAuditor.Core.Interfaces;
using CsvHelper;
using CsvHelper.Configuration;
using ExcelDataReader;

namespace ASVSSecurityAuditor.Web.Services;

public class ImportService : IImportService
{
    private readonly IASVSRepository _repository;

    public ImportService(IASVSRepository repository)
    {
        _repository = repository;
    }

    public async Task<ImportResultDto> ImportFromCsvAsync(Stream fileStream)
    {
        var result = new ImportResultDto();
        try
        {
            using var reader = new StreamReader(fileStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            using var csv = new CsvReader(reader, new CsvConfiguration(System.Globalization.CultureInfo.InvariantCulture)
            {
                BadDataFound = null,
                MissingFieldFound = null,
                HeaderValidated = null,
                TrimOptions = TrimOptions.Trim
            });

            await csv.ReadAsync();
            csv.ReadHeader();
            var headers = csv.HeaderRecord ?? Array.Empty<string>();
            var chapters = new Dictionary<string, Chapter>(StringComparer.OrdinalIgnoreCase);

            while (await csv.ReadAsync())
            {
                var itemCode = GetField(csv, headers, "Item", "ItemCode", "Requirement", "RequirementId", "Requirement ID", "ASVS", "Control");
                var description = GetField(csv, headers, "Description", "Requirement Description", "Requirement", "Control Description", "Text");

                if (string.IsNullOrWhiteSpace(itemCode) || string.IsNullOrWhiteSpace(description))
                {
                    continue;
                }

                itemCode = NormalizeItemCode(itemCode);
                if (!Regex.IsMatch(itemCode, @"^\d+\.\d+\.\d+"))
                {
                    continue;
                }

                var chapterCode = GetField(csv, headers, "Chapter Code", "ChapterId", "Chapter ID");
                var chapterName = GetField(csv, headers, "Chapter", "Chapter Name");
                var sectionCode = GetField(csv, headers, "Section Code", "SectionId", "Section ID");
                var sectionName = GetField(csv, headers, "Section", "Section Name");

                var itemParts = itemCode.Split('.');
                chapterCode = NormalizeChapterCode(chapterCode, itemParts[0]);
                sectionCode = string.IsNullOrWhiteSpace(sectionCode) ? $"V{itemParts[0]}.{itemParts[1]}" : NormalizeSectionCode(sectionCode);
                chapterName = string.IsNullOrWhiteSpace(chapterName) ? $"{chapterCode} - Chapter {itemParts[0]}" : NormalizeChapterName(chapterCode, chapterName);
                sectionName = string.IsNullOrWhiteSpace(sectionName) ? $"{sectionCode} Requirements" : NormalizeSectionName(sectionCode, sectionName);

                if (!chapters.TryGetValue(chapterCode, out var chapter))
                {
                    chapter = new Chapter
                    {
                        ChapterId = chapterCode,
                        Name = chapterName,
                        SortOrder = ParseSortOrder(itemParts[0]),
                        Sections = new List<Section>()
                    };
                    chapters.Add(chapterCode, chapter);
                }

                var section = chapter.Sections.FirstOrDefault(s => s.SectionId.Equals(sectionCode, StringComparison.OrdinalIgnoreCase));
                if (section == null)
                {
                    section = new Section
                    {
                        SectionId = sectionCode,
                        Name = sectionName,
                        SortOrder = ParseSortOrder(itemParts[1]),
                        Requirements = new List<ASVSRequirement>()
                    };
                    chapter.Sections.Add(section);
                }

                section.Requirements.Add(new ASVSRequirement
                {
                    ItemCode = itemCode,
                    Description = description,
                    Cwe = ParseNullableInt(GetField(csv, headers, "CWE", "CWE ID", "CWE-ID")),
                    Level = ParseLevel(csv, headers),
                    CreatedAt = DateTime.UtcNow
                });
            }

            var chapterList = chapters.Values.OrderBy(c => c.SortOrder).ToList();
            await _repository.BulkInsertChaptersAsync(chapterList);

            result.Success = true;
            result.ChaptersImported = chapterList.Count;
            result.SectionsImported = chapterList.SelectMany(c => c.Sections).Count();
            result.RequirementsImported = chapterList.SelectMany(c => c.Sections).SelectMany(s => s.Requirements).Count();
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add(ex.Message);
        }

        return result;
    }

    public async Task<ImportResultDto> ImportFromXlsxAsync(Stream fileStream)
    {
        var result = new ImportResultDto();
        try
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            using var reader = ExcelReaderFactory.CreateReader(fileStream);
            var dataSet = reader.AsDataSet();

            var chapters = new List<Chapter>();
            var chapterSortOrder = 0;

            var chapterNameMap = new Dictionary<string, string>
            {
                { "Architecture", "V1" }, { "Authentication", "V2" }, { "Session Management", "V3" },
                { "Access Control", "V4" }, { "Validation", "V5" }, { "Cryptography", "V6" },
                { "Error Handling", "V7" }, { "Data Protection", "V8" }, { "Communications", "V9" },
                { "Malicious Code", "V10" }, { "Business Logic", "V11" }, { "Files and Resources", "V12" },
                { "API", "V13" }, { "Configuration", "V14" }
            };

            foreach (System.Data.DataTable table in dataSet.Tables)
            {
                if (table.TableName == "ASVS Status" || !chapterNameMap.TryGetValue(table.TableName, out var chapterCode))
                    continue;

                chapterSortOrder++;
                var chapter = new Chapter
                {
                    ChapterId = chapterCode,
                    Name = $"{chapterCode} - {table.TableName}",
                    SortOrder = chapterSortOrder,
                    Sections = new List<Section>()
                };

                Section? currentSection = null;
                var sectionSortOrder = 0;

                for (int row = 1; row < table.Rows.Count; row++)
                {
                    var itemVal = table.Rows[row][0]?.ToString()?.Trim() ?? "";
                    var description = table.Rows[row][3]?.ToString()?.Trim() ?? "";

                    if (string.IsNullOrEmpty(itemVal) && !string.IsNullOrEmpty(description) && description.StartsWith("V"))
                    {
                        sectionSortOrder++;
                        var match = Regex.Match(description, @"^(V\d+\.\d+)\s+(.+)$");
                        if (match.Success)
                        {
                            currentSection = new Section
                            {
                                SectionId = match.Groups[1].Value,
                                Name = description,
                                SortOrder = sectionSortOrder,
                                Requirements = new List<ASVSRequirement>()
                            };
                            chapter.Sections.Add(currentSection);
                        }
                    }
                    else if (!string.IsNullOrEmpty(itemVal) && Regex.IsMatch(itemVal, @"^\d+\.\d+\.\d+"))
                    {
                        if (currentSection == null)
                        {
                            sectionSortOrder++;
                            currentSection = new Section
                            {
                                SectionId = itemVal,
                                Name = $"{itemVal} Requirements",
                                SortOrder = sectionSortOrder,
                                Requirements = new List<ASVSRequirement>()
                            };
                            chapter.Sections.Add(currentSection);
                        }

                        var cweStr = table.Rows[row][1]?.ToString()?.Trim();
                        int? cwe = null;
                        if (int.TryParse(cweStr, out var cweVal)) cwe = cweVal;

                        var levelStr = table.Rows[row][2]?.ToString()?.Trim();
                        int level = int.TryParse(levelStr, out var lv) ? lv : 1;

                        currentSection.Requirements.Add(new ASVSRequirement
                        {
                            ItemCode = itemVal,
                            Description = description,
                            Cwe = cwe,
                            Level = level,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }

                chapters.Add(chapter);
            }

            await _repository.BulkInsertChaptersAsync(chapters);

            result.Success = true;
            result.ChaptersImported = chapters.Count;
            result.SectionsImported = chapters.SelectMany(c => c.Sections).Count();
            result.RequirementsImported = chapters.SelectMany(c => c.Sections).SelectMany(s => s.Requirements).Count();
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add(ex.Message);
        }
        return result;
    }

    private static string GetField(CsvReader csv, string[] headers, params string[] names)
    {
        foreach (var name in names)
        {
            var header = headers.FirstOrDefault(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (header != null && csv.TryGetField(header, out string? value))
            {
                return value?.Trim() ?? "";
            }
        }

        return "";
    }

    private static string NormalizeItemCode(string value)
    {
        var match = Regex.Match(value, @"(\d+\.\d+\.\d+)");
        return match.Success ? match.Groups[1].Value : value.Trim();
    }

    private static string NormalizeChapterCode(string value, string defaultNumber)
    {
        if (Regex.IsMatch(value ?? "", @"^V\d+$", RegexOptions.IgnoreCase))
        {
            return value?.Trim().ToUpperInvariant() ?? "";
        }

        var match = Regex.Match(value ?? "", @"(\d+)");
        return $"V{(match.Success ? match.Groups[1].Value : defaultNumber)}";
    }

    private static string NormalizeSectionCode(string value)
    {
        if (Regex.IsMatch(value ?? "", @"^V\d+\.\d+$", RegexOptions.IgnoreCase))
        {
            return value?.Trim().ToUpperInvariant() ?? "";
        }

        var match = Regex.Match(value ?? "", @"(\d+\.\d+)");
        return match.Success ? $"V{match.Groups[1].Value}" : value?.Trim() ?? "";
    }

    private static string NormalizeChapterName(string chapterCode, string chapterName)
    {
        return chapterName.StartsWith(chapterCode, StringComparison.OrdinalIgnoreCase)
            ? chapterName
            : $"{chapterCode} - {chapterName}";
    }

    private static string NormalizeSectionName(string sectionCode, string sectionName)
    {
        return sectionName.StartsWith(sectionCode, StringComparison.OrdinalIgnoreCase)
            ? sectionName
            : $"{sectionCode} {sectionName}";
    }

    private static int? ParseNullableInt(string value)
    {
        var match = Regex.Match(value ?? "", @"\d+");
        return match.Success && int.TryParse(match.Value, out var parsed) ? parsed : null;
    }

    private static int ParseLevel(CsvReader csv, string[] headers)
    {
        var levelText = GetField(csv, headers, "Level", "ASVS Level", "L", "Verification Level");
        if (int.TryParse(Regex.Match(levelText, @"\d+").Value, out var level) && level is >= 1 and <= 3)
        {
            return level;
        }

        for (var i = 3; i >= 1; i--)
        {
            var marker = GetField(csv, headers, $"L{i}", $"Level {i}");
            if (!string.IsNullOrWhiteSpace(marker) && !marker.Equals("0", StringComparison.OrdinalIgnoreCase)
                && !marker.Equals("false", StringComparison.OrdinalIgnoreCase)
                && !marker.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return 1;
    }

    private static int ParseSortOrder(string value)
    {
        return int.TryParse(value, out var parsed) ? parsed : 0;
    }
}
