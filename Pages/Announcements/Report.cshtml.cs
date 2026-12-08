using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;

namespace UniBoard.Pages.Announcements;

// Task 23: Zgłaszanie ogłoszeń - zalogowany użytkownik zgłasza cudze ogłoszenie,
// administrator widzi zgłoszenia w panelu /Admin/Reports
[Authorize]
public class ReportModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReportModel(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public class ReportInput
    {
        [Required(ErrorMessage = "Wybierz powód zgłoszenia")]
        [EnumDataType(typeof(ReportReason), ErrorMessage = "Wybierz powód zgłoszenia")]
        [Display(Name = "Powód zgłoszenia")]
        public ReportReason? Reason { get; set; }

        [StringLength(500, ErrorMessage = "Komentarz może mieć maksymalnie 500 znaków")]
        [Display(Name = "Komentarz (opcjonalnie)")]
        public string? Comment { get; set; }
    }

    [BindProperty]
    public ReportInput Input { get; set; } = new();

    public Announcement Announcement { get; private set; } = default!;

    // true, gdy użytkownik już wcześniej zgłosił to ogłoszenie - zamiast formularza pokazujemy informację
    public bool AlreadyReported { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var check = await LoadAndCheckAsync(id);
        if (check is not null)
        {
            return check;
        }

        AlreadyReported = await HasReportedAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var check = await LoadAndCheckAsync(id);
        if (check is not null)
        {
            return check;
        }

        if (await HasReportedAsync(id))
        {
            TempData["Message"] = "To ogłoszenie zostało już przez Ciebie zgłoszone.";
            return RedirectToPage("./Details", new { id });
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var comment = Input.Comment?.Trim();
        _context.Reports.Add(new Report
        {
            AnnouncementId = id,
            ReporterId = _userManager.GetUserId(User)!,
            Reason = Input.Reason!.Value,
            Comment = string.IsNullOrEmpty(comment) ? null : comment,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        TempData["Message"] = "Dziękujemy! Zgłoszenie zostało przekazane administratorowi.";
        return RedirectToPage("./Details", new { id });
    }

    // null = wszystko w porządku; w przeciwnym razie wynik do zwrócenia (404 / 403)
    private async Task<IActionResult?> LoadAndCheckAsync(int id)
    {
        var announcement = await _context.Announcements
            .AsNoTracking()
            .Include(a => a.Category)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (announcement is null)
        {
            return NotFound();
        }

        // Własnego ogłoszenia nie zgłaszamy - autor może je edytować lub usunąć
        if (announcement.AuthorId == _userManager.GetUserId(User))
        {
            return Forbid();
        }

        Announcement = announcement;
        return null;
    }

    private Task<bool> HasReportedAsync(int announcementId)
    {
        var userId = _userManager.GetUserId(User);
        return _context.Reports.AnyAsync(r => r.AnnouncementId == announcementId && r.ReporterId == userId);
    }
}
