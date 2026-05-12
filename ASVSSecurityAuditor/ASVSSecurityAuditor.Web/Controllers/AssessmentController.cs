using System.Security.Claims;
using ASVSSecurityAuditor.Core.Enums;
using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASVSSecurityAuditor.Web.Controllers;

[Authorize]
public class AssessmentController : Controller
{
    private readonly IAssessmentService _assessmentService;

    public AssessmentController(IAssessmentService assessmentService)
    {
        _assessmentService = assessmentService;
    }

    public async Task<IActionResult> Index()
    {
        var assessments = await _assessmentService.GetAllAssessmentsAsync();
        return View(assessments);
    }

    public IActionResult Create()
    {
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Create(string name, string? description)
    {
        if (string.IsNullOrEmpty(name))
        {
            ModelState.AddModelError("", "Le nom est obligatoire.");
            return View();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var assessment = await _assessmentService.CreateAssessmentAsync(name, description, userId);
        return RedirectToAction(nameof(Evaluate), new { id = assessment.Id });
    }

    public async Task<IActionResult> Evaluate(int id)
    {
        var detail = await _assessmentService.GetAssessmentDetailAsync(id);
        if (detail == null) return NotFound();

        var groups = detail.Results
            .GroupBy(r => r.ChapterName)
            .Select(cg => new EvaluateChapterGroup
            {
                ChapterName = cg.Key,
                Sections = cg.GroupBy(r => r.SectionName)
                    .Select(sg => new EvaluateSectionGroup
                    {
                        SectionName = sg.Key,
                        Requirements = sg.Select(r => new EvaluateRequirementItem
                        {
                            RequirementId = r.RequirementId,
                            ItemCode = r.ItemCode,
                            Description = r.Description,
                            Cwe = r.Cwe,
                            Level = r.Level,
                            Status = r.Status,
                            Notes = r.Notes
                        }).OrderBy(r => r.ItemCode).ToList()
                    }).OrderBy(s => s.SectionName).ToList()
            }).OrderBy(c => c.ChapterName).ToList();

        var vm = new AssessmentEvaluateViewModel
        {
            AssessmentId = detail.Id,
            AssessmentName = detail.Name,
            Description = detail.Description,
            Chapters = groups,
            TotalRequirements = detail.Results.Count,
            EvaluatedCount = detail.Results.Count(r => r.Status != AssessmentStatus.Pending),
            ProgressPercentage = detail.Results.Count > 0 ? Math.Round((double)detail.Results.Count(r => r.Status != AssessmentStatus.Pending) / detail.Results.Count * 100, 1) : 0
        };

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateResult([FromBody] UpdateResultRequest request)
    {
        await _assessmentService.UpdateResultAsync(request.AssessmentId, request.RequirementId, request.Status, request.Notes);
        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> Complete(int id)
    {
        await _assessmentService.CompleteAssessmentAsync(id);
        TempData["Success"] = "Audit terminé avec succès.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        await _assessmentService.DeleteAssessmentAsync(id);
        TempData["Success"] = "Audit supprimé.";
        return RedirectToAction(nameof(Index));
    }
}

public class UpdateResultRequest
{
    public int AssessmentId { get; set; }
    public int RequirementId { get; set; }
    public AssessmentStatus Status { get; set; }
    public string? Notes { get; set; }
}
