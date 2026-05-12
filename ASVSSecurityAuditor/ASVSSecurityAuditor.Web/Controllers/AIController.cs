using ASVSSecurityAuditor.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASVSSecurityAuditor.Web.Controllers;

[Authorize]
public class AIController : Controller
{
    private const int MaxItemCodeLength = 40;
    private const int MaxDescriptionLength = 4_000;

    private readonly IAIExplanationService _aiService;
    private readonly IASVSRepository _asvsRepo;

    public AIController(IAIExplanationService aiService, IASVSRepository asvsRepo)
    {
        _aiService = aiService;
        _asvsRepo = asvsRepo;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Explain([FromBody] ExplainRequest? request)
    {
        if (request == null)
        {
            return BadRequest(new { error = "Requête invalide." });
        }

        var itemCode = NormalizeInput(request.ItemCode, MaxItemCodeLength);
        var description = NormalizeInput(request.Description, MaxDescriptionLength);
        if (string.IsNullOrWhiteSpace(itemCode) || string.IsNullOrWhiteSpace(description))
        {
            return BadRequest(new { error = "ItemCode et Description sont requis." });
        }

        var explanation = await _aiService.GetExplanationAsync(itemCode, description);
        return Json(new { explanation });
    }

    [HttpGet]
    public async Task<IActionResult> ExplainRequirement(int id)
    {
        if (id <= 0)
        {
            return BadRequest(new { error = "Identifiant invalide." });
        }

        var req = await _asvsRepo.GetRequirementByIdAsync(id);
        if (req == null) return NotFound();
        var explanation = await _aiService.GetExplanationAsync(req.ItemCode, req.Description);
        return Json(new { itemCode = req.ItemCode, explanation });
    }

    private static string NormalizeInput(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
    }
}

public class ExplainRequest
{
    public string ItemCode { get; set; } = "";
    public string Description { get; set; } = "";
}
