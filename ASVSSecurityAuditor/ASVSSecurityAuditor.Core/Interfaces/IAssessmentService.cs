using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Enums;

namespace ASVSSecurityAuditor.Core.Interfaces;

public interface IAssessmentService
{
    Task<IEnumerable<AssessmentListDto>> GetAllAssessmentsAsync();
    Task<AssessmentDetailDto?> GetAssessmentDetailAsync(int id);
    Task<AssessmentDetailDto> CreateAssessmentAsync(string name, string? description, string userId);
    Task UpdateResultAsync(int assessmentId, int requirementId, AssessmentStatus status, string? notes);
    Task CompleteAssessmentAsync(int id);
    Task DeleteAssessmentAsync(int id);
}
