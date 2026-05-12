using ASVSSecurityAuditor.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASVSSecurityAuditor.Web.Controllers;

[Authorize]
public class ReportController : Controller
{
    private readonly ICodeScanReportStore _scanReportStore;

    public ReportController(ICodeScanReportStore scanReportStore)
    {
        _scanReportStore = scanReportStore;
    }

    public async Task<IActionResult> Index()
    {
        var reports = await _scanReportStore.GetSummariesAsync();
        return View(reports);
    }

    public async Task<IActionResult> Details(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            TempData["Error"] = "Identifiant de rapport manquant.";
            return RedirectToAction(nameof(Index));
        }

        var report = await _scanReportStore.GetByIdAsync(id);
        if (report == null)
        {
            TempData["Error"] = "Rapport de scan introuvable.";
            return RedirectToAction(nameof(Index));
        }

        return View("~/Views/CodeScan/Details.cshtml", report);
    }
}
