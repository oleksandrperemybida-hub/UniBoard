using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;

namespace UniBoard.Pages.Admin;

// Task 23: Zgłaszanie ogłoszeń - lista zgłoszeń w panelu administratora.
// Administrator może odrzucić zgłoszenie (oznaczyć jako rozpatrzone) albo usunąć zgłoszone ogłoszenie.
[Authorize(Roles = AppRoles.Administrator)]
public class ReportsModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public ReportsModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public IList<Report> Reports { get; private set; } = new List<Report>();

    // false (domyślnie) = tylko nowe zgłoszenia, true = także rozpatrzone
    [BindProperty(SupportsGet = true)]
    public bool ShowAll { get; set; }

    public int OpenCount { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        var query = _context.Reports
            .AsNoTracking()
            .Include(r => r.Announcement)!.ThenInclude(a => a!.Category)
            .Include(r => r.Reporter)
            .AsQueryable();

        if (!ShowAll)
        {
            query = query.Where(r => !r.IsResolved);
        }

        // nowe na górze, w ramach statusu - najnowsze najpierw
        Reports = await query
            .OrderBy(r => r.IsResolved)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync();

        OpenCount = await _context.Reports.CountAsync(r => !r.IsResolved);
    }

    // Odrzucenie zgłoszenia - ogłoszenie zostaje, zgłoszenie znika z listy nowych
    public async Task<IActionResult> OnPostDismissAsync(int id, bool showAll = false)
    {
        var report = await _context.Reports.FindAsync(id);
        if (report is null)
        {
            return NotFound();
        }

        report.IsResolved = true;
        await _context.SaveChangesAsync();

        StatusMessage = "Zgłoszenie zostało odrzucone (oznaczone jako rozpatrzone).";
        return RedirectToPage(new { showAll });
    }

    // Usunięcie zgłoszonego ogłoszenia - razem z nim znikają wszystkie jego zgłoszenia (kaskada)
    public async Task<IActionResult> OnPostDeleteAnnouncementAsync(int id, bool showAll = false)
    {
        var report = await _context.Reports
            .Include(r => r.Announcement)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (report?.Announcement is null)
        {
            return NotFound();
        }

        // tytuł zapamiętujemy przed usunięciem - po SaveChanges EF czyści nawigację report.Announcement
        var title = report.Announcement.Title;
        _context.Announcements.Remove(report.Announcement);
        await _context.SaveChangesAsync();

        StatusMessage = $"Ogłoszenie „{title}” zostało usunięte razem ze zgłoszeniami.";
        return RedirectToPage(new { showAll });
    }
}
