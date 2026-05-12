using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Entities;
using ASVSSecurityAuditor.Core.Enums;
using ASVSSecurityAuditor.Core.Interfaces;

namespace ASVSSecurityAuditor.Web.Services;

public class AssessmentService : IAssessmentService
{
    private readonly IAssessmentRepository _assessmentRepo;
    private readonly IASVSRepository _asvsRepo;

    public AssessmentService(IAssessmentRepository assessmentRepo, IASVSRepository asvsRepo)
    {
        _assessmentRepo = assessmentRepo;
        _asvsRepo = asvsRepo;
    }

    public async Task<IEnumerable<AssessmentListDto>> GetAllAssessmentsAsync()
    {
        var assessments = await _assessmentRepo.GetAllAssessmentsAsync();
        return assessments.Select(a =>
        {
            var total = a.Results.Count;
            var evaluated = a.Results.Count(r => r.Status != AssessmentStatus.Pending);
            var valid = a.Results.Count(r => r.Status == AssessmentStatus.Valid);
            var na = a.Results.Count(r => r.Status == AssessmentStatus.NotApplicable);
            var applicable = total - na;
            var compliance = applicable > 0 ? Math.Round((double)valid / applicable * 100, 1) : 0;
            return new AssessmentListDto
            {
                Id = a.Id,
                Name = a.Name,
                Description = a.Description,
                CreatedAt = a.CreatedAt,
                CompletedAt = a.CompletedAt,
                TotalRequirements = total,
                EvaluatedCount = evaluated,
                CompliancePercentage = compliance
            };
        });
    }

    public async Task<AssessmentDetailDto?> GetAssessmentDetailAsync(int id)
    {
        var assessment = await _assessmentRepo.GetAssessmentByIdAsync(id);
        if (assessment == null) return null;

        var allRequirements = await _asvsRepo.GetAllRequirementsAsync();
        var existingResults = assessment.Results.ToDictionary(r => r.ASVSRequirementId);

        var results = allRequirements.Select(req =>
        {
            existingResults.TryGetValue(req.Id, out var existing);
            return new RequirementResultDto
            {
                RequirementId = req.Id,
                ItemCode = req.ItemCode,
                Description = req.Description,
                Cwe = req.Cwe,
                Level = req.Level,
                SectionName = req.Section.Name,
                ChapterName = req.Section.Chapter.Name,
                Status = existing?.Status ?? AssessmentStatus.Pending,
                Notes = existing?.Notes,
                ChapterId = req.Section.ChapterId,
                SectionId = req.SectionId
            };
        }).ToList();

        return new AssessmentDetailDto
        {
            Id = assessment.Id,
            Name = assessment.Name,
            Description = assessment.Description,
            CreatedAt = assessment.CreatedAt,
            CompletedAt = assessment.CompletedAt,
            Results = results
        };
    }

    public async Task<AssessmentDetailDto> CreateAssessmentAsync(string name, string? description, string userId)
    {
        var assessment = new Assessment
        {
            Name = name,
            Description = description,
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };
        var created = await _assessmentRepo.CreateAssessmentAsync(assessment);
        var detail = await GetAssessmentDetailAsync(created.Id);
        return detail!;
    }

    public async Task UpdateResultAsync(int assessmentId, int requirementId, AssessmentStatus status, string? notes)
    {
        await _assessmentRepo.SetResultAsync(assessmentId, requirementId, status, notes);
    }

    public async Task CompleteAssessmentAsync(int id)
    {
        var assessment = await _assessmentRepo.GetAssessmentByIdAsync(id);
        if (assessment != null)
        {
            assessment.CompletedAt = DateTime.UtcNow;
            await _assessmentRepo.UpdateAssessmentAsync(assessment);
        }
    }

    public async Task DeleteAssessmentAsync(int id)
    {
        await _assessmentRepo.DeleteAssessmentAsync(id);
    }
}
