using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;

namespace UniBoard.Pages.Admin
{
    [Authorize(Roles = "Administrator")]
    public class IndexModel : PageModel
    {
        private readonly ApplicationDbContext _context;

        public IndexModel(ApplicationDbContext context)
        {
            _context = context;
        }

        public IList<Announcement> Announcements { get; set; } = new List<Announcement>();

        // Task 23: liczba nowych (nierozpatrzonych) zgłoszeń dla każdego ogłoszenia - kolumna "Status"
        public IDictionary<int, int> OpenReportCounts { get; set; } = new Dictionary<int, int>();

        [TempData]
        public string? StatusMessage { get; set; }

        public async Task OnGetAsync()
        {
            Announcements = await _context.Announcements
                .Include(a => a.Category)
                .Include(a => a.Author)
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync();

            OpenReportCounts = await _context.Reports
                .Where(r => !r.IsResolved)
                .GroupBy(r => r.AnnouncementId)
                .Select(g => new { AnnouncementId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AnnouncementId, x => x.Count);
        }

        public async Task<IActionResult> OnPostDeleteAsync(int id)
        {
            var announcement = await _context.Announcements.FindAsync(id);
            if (announcement == null)
            {
                return NotFound();
            }

            _context.Announcements.Remove(announcement);
            await _context.SaveChangesAsync();

            StatusMessage = "Ogłoszenie zostało usunięte przez administratora.";
            return RedirectToPage();
        }
    }
}