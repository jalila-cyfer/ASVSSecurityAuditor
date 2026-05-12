using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Core.Entities;
using ASVSSecurityAuditor.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ASVSSecurityAuditor.Web.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly IImportService _importService;
    private readonly IASVSRepository _asvsRepo;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AdminController(
        IImportService importService,
        IASVSRepository asvsRepo,
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _importService = importService;
        _asvsRepo = asvsRepo;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index()
    {
        var chapters = await _asvsRepo.GetAllChaptersAsync();
        ViewBag.RequirementCount = await _asvsRepo.GetRequirementCountAsync();
        ViewBag.ChapterCount = chapters.Count();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            TempData["Error"] = "Veuillez sélectionner un fichier à importer.";
            return RedirectToAction(nameof(Index));
        }

        using var stream = file.OpenReadStream();
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var result = extension switch
        {
            ".csv" => await _importService.ImportFromCsvAsync(stream),
            ".xlsx" => await _importService.ImportFromXlsxAsync(stream),
            _ => new Core.DTOs.ImportResultDto
            {
                Success = false,
                Errors = { "Type de fichier non pris en charge. Importez un fichier CSV, ou une checklist XLSX pour compatibilité." }
            }
        };

        if (result.Success)
        {
            TempData["Success"] = $"{result.RequirementsImported} exigences importées dans {result.ChaptersImported} chapitres et {result.SectionsImported} sections.";
        }
        else
        {
            TempData["Error"] = $"Échec de l'import : {string.Join(", ", result.Errors)}";
        }
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Requirements()
    {
        var requirements = await _asvsRepo.GetAllRequirementsAsync();
        return View(requirements);
    }

    public async Task<IActionResult> Users()
    {
        var currentUserId = _userManager.GetUserId(User);
        var users = await _userManager.Users.OrderBy(user => user.Email).ToListAsync();
        var model = new List<AdminUserRoleViewModel>();

        foreach (var user in users)
        {
            model.Add(new AdminUserRoleViewModel
            {
                UserId = user.Id,
                Email = user.Email ?? user.UserName ?? user.Id,
                IsAdmin = await _userManager.IsInRoleAsync(user, "Admin"),
                IsCurrentUser = user.Id == currentUserId
            });
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAdminRole(string userId, bool isAdmin)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            TempData["Error"] = "Utilisateur introuvable.";
            return RedirectToAction(nameof(Users));
        }

        if (!await _roleManager.RoleExistsAsync("Admin"))
        {
            await _roleManager.CreateAsync(new IdentityRole("Admin"));
        }

        if (isAdmin)
        {
            if (!await _userManager.IsInRoleAsync(user, "Admin"))
            {
                await _userManager.AddToRoleAsync(user, "Admin");
            }
            TempData["Success"] = $"{user.Email} est maintenant administrateur.";
            return RedirectToAction(nameof(Users));
        }

        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "Vous ne pouvez pas retirer votre propre rôle administrateur.";
            return RedirectToAction(nameof(Users));
        }

        var admins = await _userManager.GetUsersInRoleAsync("Admin");
        if (admins.Count <= 1 && await _userManager.IsInRoleAsync(user, "Admin"))
        {
            TempData["Error"] = "Impossible de retirer le dernier administrateur.";
            return RedirectToAction(nameof(Users));
        }

        if (await _userManager.IsInRoleAsync(user, "Admin"))
        {
            await _userManager.RemoveFromRoleAsync(user, "Admin");
        }

        TempData["Success"] = $"{user.Email} n'est plus administrateur.";
        return RedirectToAction(nameof(Users));
    }

    public async Task<IActionResult> CreateRequirement()
    {
        await PopulateSectionsAsync();
        return View(new ASVSRequirement { Level = 1 });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRequirement(ASVSRequirement requirement)
    {
        ModelState.Remove(nameof(ASVSRequirement.Section));
        ModelState.Remove(nameof(ASVSRequirement.AssessmentResults));

        if (!ModelState.IsValid)
        {
            await PopulateSectionsAsync(requirement.SectionId);
            return View(requirement);
        }

        requirement.CreatedAt = DateTime.UtcNow;
        await _asvsRepo.CreateRequirementAsync(requirement);
        TempData["Success"] = "Exigence créée avec succès.";
        return RedirectToAction(nameof(Requirements));
    }

    public async Task<IActionResult> EditRequirement(int id)
    {
        var requirement = await _asvsRepo.GetRequirementByIdAsync(id);
        if (requirement == null) return NotFound();

        await PopulateSectionsAsync(requirement.SectionId);
        return View(requirement);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditRequirement(int id, ASVSRequirement requirement)
    {
        if (id != requirement.Id) return BadRequest();

        ModelState.Remove(nameof(ASVSRequirement.Section));
        ModelState.Remove(nameof(ASVSRequirement.AssessmentResults));

        if (!ModelState.IsValid)
        {
            await PopulateSectionsAsync(requirement.SectionId);
            return View(requirement);
        }

        await _asvsRepo.UpdateRequirementAsync(requirement);
        TempData["Success"] = "Exigence mise à jour avec succès.";
        return RedirectToAction(nameof(Requirements));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRequirement(int id)
    {
        await _asvsRepo.DeleteRequirementAsync(id);
        TempData["Success"] = "Exigence supprimée avec succès.";
        return RedirectToAction(nameof(Requirements));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearData()
    {
        await _asvsRepo.ClearAllDataAsync();
        TempData["Success"] = "Toutes les données ont été supprimées avec succès.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateSectionsAsync(int? selectedSectionId = null)
    {
        var sections = (await _asvsRepo.GetAllSectionsAsync())
            .Select(s => new SelectListItem($"{s.SectionId} - {s.Name}", s.Id.ToString(), s.Id == selectedSectionId))
            .ToList();

        ViewBag.Sections = sections;
    }
}
