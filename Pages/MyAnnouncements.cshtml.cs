using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;

namespace UniBoard.Pages;

// Task 21: Panel "Moje ogłoszenia" - lista własnych ogłoszeń i oznaczanie ich jako nieaktualne
[Authorize]
public class MyAnnouncementsModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public MyAnnouncementsModel(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public IList<Announcement> Announcements { get; private set; } = new List<Announcement>();

    public int ActiveCount => Announcements.Count(a => !a.IsOutdated);
    public int OutdatedCount => Announcements.Count(a => a.IsOutdated);

    public async Task<IActionResult> OnGetAsync()
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        // Wszystkie ogłoszenia zalogowanego użytkownika (także nieaktualne): najpierw aktualne, potem od najnowszych
        Announcements = await _context.Announcements
            .AsNoTracking()
            .Include(a => a.Category)
            .Where(a => a.AuthorId == userId)
            .OrderBy(a => a.IsOutdated)
            .ThenByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .ToListAsync();

        return Page();
    }

    // POST /MyAnnouncements?handler=MarkOutdated&id=5
    public Task<IActionResult> OnPostMarkOutdatedAsync(int id) => SetOutdatedAsync(id, outdated: true);

    // POST /MyAnnouncements?handler=Restore&id=5
    public Task<IActionResult> OnPostRestoreAsync(int id) => SetOutdatedAsync(id, outdated: false);

    private async Task<IActionResult> SetOutdatedAsync(int id, bool outdated)
    {
        var announcement = await _context.Announcements.FirstOrDefaultAsync(a => a.Id == id);
        if (announcement is null)
        {
            return NotFound();
        }

        // Status może zmienić tylko autor ogłoszenia
        var userId = _userManager.GetUserId(User);
        if (userId is null || announcement.AuthorId != userId)
        {
            return Forbid();
        }

        if (announcement.IsOutdated != outdated)
        {
            announcement.IsOutdated = outdated;
            await _context.SaveChangesAsync();
        }

        TempData["Message"] = outdated
            ? $"Ogłoszenie „{announcement.Title}” oznaczono jako nieaktualne – nie jest już widoczne na stronie głównej."
            : $"Ogłoszenie „{announcement.Title}” jest znowu aktualne i widoczne na stronie głównej.";

        return RedirectToPage();
    }
}
