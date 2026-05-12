using ASVSSecurityAuditor.Core.Entities;
using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface IAssessmentRepository
{
    Task<IEnumerable<Assessment>> GetAllAssessmentsAsync();
    Task<Assessment?> GetAssessmentByIdAsync(int id);
    Task<Assessment> CreateAssessmentAsync(Assessment assessment);
    Task UpdateAssessmentAsync(Assessment assessment);
    Task DeleteAssessmentAsync(int id);
    Task<IEnumerable<AssessmentResult>> GetResultsByAssessmentAsync(int assessmentId);
    Task<AssessmentResult?> GetResultAsync(int assessmentId, int requirementId);
    Task<AssessmentResult> SetResultAsync(int assessmentId, int requirementId, AssessmentStatus status, string? notes = null);
    Task BulkSetResultsAsync(int assessmentId, Dictionary<int, (AssessmentStatus Status, string? Notes)> results);
}
