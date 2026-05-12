using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace ASVSSecurityAuditor.Web.Controllers;

public class HomeController : Controller
{
    private readonly IASVSRepository _asvsRepo;
    private readonly IAssessmentService _assessmentService;

    public HomeController(IASVSRepository asvsRepo, IAssessmentService assessmentService)
    {
        _asvsRepo = asvsRepo;
        _assessmentService = assessmentService;
    }

    public async Task<IActionResult> Index()
    {
        var chapters = await _asvsRepo.GetAllChaptersAsync();
        var assessments = await _assessmentService.GetAllAssessmentsAsync();
        var reqCount = await _asvsRepo.GetRequirementCountAsync();

        var vm = new DashboardViewModel
        {
            TotalRequirements = reqCount,
            TotalChapters = chapters.Count(),
            TotalAssessments = assessments.Count(),
            CompletedAssessments = assessments.Count(a => a.CompletedAt.HasValue),
            OverallCompliance = assessments.Any() ? Math.Round(assessments.Average(a => a.CompliancePercentage), 1) : 0,
            RecentAssessments = assessments.Take(5).Select(a => new RecentAssessmentViewModel
            {
                Id = a.Id, Name = a.Name, CreatedAt = a.CreatedAt, CompliancePercentage = a.CompliancePercentage
            }).ToList(),
            ChapterCompliance = chapters.Select(c => new ChapterComplianceViewModel
            {
                ChapterName = c.Name, TotalRequirements = 0, CompliancePercentage = 0
            }).ToList()
        };

        return View(vm);
    }
}
