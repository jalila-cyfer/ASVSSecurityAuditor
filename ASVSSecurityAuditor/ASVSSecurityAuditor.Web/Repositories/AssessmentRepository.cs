using ASVSSecurityAuditor.Core.Entities;
using ASVSSecurityAuditor.Core.Enums;
using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace ASVSSecurityAuditor.Web.Repositories;

public class AssessmentRepository : IAssessmentRepository
{
    private readonly ApplicationDbContext _context;

    public AssessmentRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Assessment>> GetAllAssessmentsAsync()
    {
        return await _context.Assessments.Include(a => a.Results).OrderByDescending(a => a.CreatedAt).ToListAsync();
    }

    public async Task<Assessment?> GetAssessmentByIdAsync(int id)
    {
        return await _context.Assessments.Include(a => a.Results).ThenInclude(r => r.Requirement).ThenInclude(r => r.Section).ThenInclude(s => s.Chapter).FirstOrDefaultAsync(a => a.Id == id);
    }

    public async Task<Assessment> CreateAssessmentAsync(Assessment assessment)
    {
        _context.Assessments.Add(assessment);
        await _context.SaveChangesAsync();
        return assessment;
    }

    public async Task UpdateAssessmentAsync(Assessment assessment)
    {
        _context.Assessments.Update(assessment);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAssessmentAsync(int id)
    {
        var assessment = await _context.Assessments.FindAsync(id);
        if (assessment != null)
        {
            _context.Assessments.Remove(assessment);
            await _context.SaveChangesAsync();
        }
    }

    public async Task<IEnumerable<AssessmentResult>> GetResultsByAssessmentAsync(int assessmentId)
    {
        return await _context.AssessmentResults.Where(r => r.AssessmentId == assessmentId).ToListAsync();
    }

    public async Task<AssessmentResult?> GetResultAsync(int assessmentId, int requirementId)
    {
        return await _context.AssessmentResults.FirstOrDefaultAsync(r => r.AssessmentId == assessmentId && r.ASVSRequirementId == requirementId);
    }

    public async Task<AssessmentResult> SetResultAsync(int assessmentId, int requirementId, AssessmentStatus status, string? notes = null)
    {
        var result = await _context.AssessmentResults.FirstOrDefaultAsync(r => r.AssessmentId == assessmentId && r.ASVSRequirementId == requirementId);
        if (result == null)
        {
            result = new AssessmentResult
            {
                AssessmentId = assessmentId,
                ASVSRequirementId = requirementId,
                Status = status,
                Notes = notes,
                EvaluatedAt = status != AssessmentStatus.Pending ? DateTime.UtcNow : null,
                LastModifiedAt = DateTime.UtcNow
            };
            _context.AssessmentResults.Add(result);
        }
        else
        {
            result.Status = status;
            result.Notes = notes;
            result.EvaluatedAt = status != AssessmentStatus.Pending ? DateTime.UtcNow : null;
            result.LastModifiedAt = DateTime.UtcNow;
            _context.AssessmentResults.Update(result);
        }
        await _context.SaveChangesAsync();
        return result;
    }

    public async Task BulkSetResultsAsync(int assessmentId, Dictionary<int, (AssessmentStatus Status, string? Notes)> results)
    {
        foreach (var kvp in results)
        {
            await SetResultAsync(assessmentId, kvp.Key, kvp.Value.Status, kvp.Value.Notes);
        }
    }
}
