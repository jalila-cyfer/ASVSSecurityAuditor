using ASVSSecurityAuditor.Core.Entities;
using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace ASVSSecurityAuditor.Web.Repositories;

public class ASVSRepository : IASVSRepository
{
    private readonly ApplicationDbContext _context;

    public ASVSRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Chapter>> GetAllChaptersAsync()
    {
        return await _context.Chapters.OrderBy(c => c.SortOrder).ToListAsync();
    }

    public async Task<IEnumerable<Section>> GetAllSectionsAsync()
    {
        return await _context.Sections
            .Include(s => s.Chapter)
            .OrderBy(s => s.Chapter.SortOrder)
            .ThenBy(s => s.SortOrder)
            .ToListAsync();
    }

    public async Task<Chapter?> GetChapterByIdAsync(int id)
    {
        return await _context.Chapters.Include(c => c.Sections).ThenInclude(s => s.Requirements).FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<IEnumerable<Section>> GetSectionsByChapterAsync(int chapterId)
    {
        return await _context.Sections.Where(s => s.ChapterId == chapterId).OrderBy(s => s.SortOrder).ToListAsync();
    }

    public async Task<Section?> GetSectionByIdAsync(int id)
    {
        return await _context.Sections.Include(s => s.Requirements).FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<IEnumerable<ASVSRequirement>> GetRequirementsBySectionAsync(int sectionId)
    {
        return await _context.Requirements.Where(r => r.SectionId == sectionId).OrderBy(r => r.ItemCode).ToListAsync();
    }

    public async Task<ASVSRequirement?> GetRequirementByIdAsync(int id)
    {
        return await _context.Requirements.Include(r => r.Section).ThenInclude(s => s.Chapter).FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<IEnumerable<ASVSRequirement>> GetAllRequirementsAsync()
    {
        return await _context.Requirements.Include(r => r.Section).ThenInclude(s => s.Chapter).OrderBy(r => r.ItemCode).ToListAsync();
    }

    public async Task<ASVSRequirement> CreateRequirementAsync(ASVSRequirement requirement)
    {
        _context.Requirements.Add(requirement);
        await _context.SaveChangesAsync();
        return requirement;
    }

    public async Task<ASVSRequirement> UpdateRequirementAsync(ASVSRequirement requirement)
    {
        _context.Requirements.Update(requirement);
        await _context.SaveChangesAsync();
        return requirement;
    }

    public async Task DeleteRequirementAsync(int id)
    {
        var req = await _context.Requirements.FindAsync(id);
        if (req != null)
        {
            _context.Requirements.Remove(req);
            await _context.SaveChangesAsync();
        }
    }

    public async Task BulkInsertChaptersAsync(IEnumerable<Chapter> chapters)
    {
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            foreach (var chapter in chapters)
            {
                var existingChapter = await _context.Chapters.FirstOrDefaultAsync(c => c.ChapterId == chapter.ChapterId);
                if (existingChapter != null)
                {
                    existingChapter.Name = chapter.Name;
                    existingChapter.SortOrder = chapter.SortOrder;
                    _context.Chapters.Update(existingChapter);
                    await _context.SaveChangesAsync();

                    foreach (var section in chapter.Sections)
                    {
                        var existingSection = await _context.Sections.FirstOrDefaultAsync(s => s.SectionId == section.SectionId && s.ChapterId == existingChapter.Id);
                        if (existingSection != null)
                        {
                            existingSection.Name = section.Name;
                            existingSection.SortOrder = section.SortOrder;
                            _context.Sections.Update(existingSection);
                            await _context.SaveChangesAsync();

                            foreach (var req in section.Requirements)
                            {
                                var existingReq = await _context.Requirements.FirstOrDefaultAsync(r => r.ItemCode == req.ItemCode);
                                if (existingReq != null)
                                {
                                    existingReq.Description = req.Description;
                                    existingReq.Cwe = req.Cwe;
                                    existingReq.Level = req.Level;
                                    existingReq.SectionId = existingSection.Id;
                                    _context.Requirements.Update(existingReq);
                                }
                                else
                                {
                                    req.SectionId = existingSection.Id;
                                    _context.Requirements.Add(req);
                                }
                            }
                            await _context.SaveChangesAsync();
                        }
                        else
                        {
                            section.ChapterId = existingChapter.Id;
                            var sectionReqs = section.Requirements.ToList();
                            section.Requirements = new List<ASVSRequirement>();
                            _context.Sections.Add(section);
                            await _context.SaveChangesAsync();

                            foreach (var req in sectionReqs)
                            {
                                req.SectionId = section.Id;
                                _context.Requirements.Add(req);
                            }
                            await _context.SaveChangesAsync();
                        }
                    }
                }
                else
                {
                    _context.Chapters.Add(chapter);
                    await _context.SaveChangesAsync();
                }
            }
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<int> GetRequirementCountAsync()
    {
        return await _context.Requirements.CountAsync();
    }

    public async Task ClearAllDataAsync()
    {
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM AssessmentResults");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM Assessments");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM Requirements");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM Sections");
        await _context.Database.ExecuteSqlRawAsync("DELETE FROM Chapters");
    }
}
