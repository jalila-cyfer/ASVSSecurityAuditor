using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace ASVSSecurityAuditor.Web.Controllers;

public class ChecklistController : Controller
{
    private readonly IASVSRepository _asvsRepo;

    public ChecklistController(IASVSRepository asvsRepo)
    {
        _asvsRepo = asvsRepo;
    }

    public async Task<IActionResult> Index(string? search, int? level)
    {
        var chapters = await _asvsRepo.GetAllChaptersAsync();
        var chapterList = chapters.ToList();

        var vm = new ChecklistViewModel { SearchTerm = search, FilterLevel = level };

        foreach (var chapter in chapterList)
        {
            var fullChapter = await _asvsRepo.GetChapterByIdAsync(chapter.Id);
            if (fullChapter == null) continue;

            var cvm = new ChapterViewModel
            {
                Id = fullChapter.Id,
                ChapterId = fullChapter.ChapterId,
                Name = fullChapter.Name
            };

            foreach (var section in fullChapter.Sections)
            {
                var svm = new SectionViewModel
                {
                    Id = section.Id,
                    SectionId = section.SectionId,
                    Name = section.Name
                };

                var reqs = section.Requirements.AsEnumerable();
                if (!string.IsNullOrEmpty(search))
                {
                    var s = search.ToLower();
                    reqs = reqs.Where(r => r.Description.ToLower().Contains(s) || r.ItemCode.ToLower().Contains(s));
                }
                if (level.HasValue)
                {
                    reqs = reqs.Where(r => r.Level == level.Value);
                }

                svm.Requirements = reqs.Select(r => new RequirementViewModel
                {
                    Id = r.Id, ItemCode = r.ItemCode, Description = r.Description, Cwe = r.Cwe, Level = r.Level
                }).ToList();

                if (svm.Requirements.Any())
                    cvm.Sections.Add(svm);
            }

            if (cvm.Sections.Any())
                vm.Chapters.Add(cvm);
        }

        return View(vm);
    }
}
