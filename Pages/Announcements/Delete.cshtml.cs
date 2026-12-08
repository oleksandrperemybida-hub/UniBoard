using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;
using UniBoard.Services;

namespace UniBoard.Pages.Announcements;

// Task 12: Usuwanie własnego ogłoszenia - usunąć może tylko autor ogłoszenia
// (usuwanie dowolnego ogłoszenia przez administratora jest w panelu /Admin - Task 15)
[Authorize]
public class DeleteModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAnnouncementImageStorage? _images;

    public DeleteModel(ApplicationDbContext context, UserManager<ApplicationUser> userManager,
        IAnnouncementImageStorage? images = null)
    {
        _context = context;
        _userManager = userManager;
        _images = images;
    }

    public Announcement Announcement { get; private set; } = default!;

    // GET: strona potwierdzenia. Normalnie użytkownik potwierdza w oknie na stronie szczegółów,
    // a ta strona jest zapasowa - gdy okno się nie otworzy (np. wyłączony JavaScript).
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var announcement = await _context.Announcements
            .AsNoTracking()
            .Include(a => a.Category)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (announcement is null)
        {
            return NotFound();
        }

        if (!IsAuthor(announcement))
        {
            return Forbid();   // cudze ogłoszenie -> 403
        }

        Announcement = announcement;
        return Page();
    }

    // POST: usunięcie rekordu z bazy (tylko po potwierdzeniu, formularz z tokenem antiforgery)
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var announcement = await _context.Announcements
            .FirstOrDefaultAsync(a => a.Id == id);

        if (announcement is null)
        {
            return NotFound();
        }

        // Autora sprawdzamy także tutaj - nie wystarczy ukryć przycisk "Usuń"
        if (!IsAuthor(announcement))
        {
            return Forbid();
        }

        var imagePath = announcement.ImagePath;
        _context.Announcements.Remove(announcement);
        await _context.SaveChangesAsync();

        // Task 20: razem z ogłoszeniem usuwamy plik zdjęcia
        _images?.Delete(imagePath);

        TempData["Message"] = "Ogłoszenie zostało usunięte.";
        return RedirectToPage("/Index");
    }

    private bool IsAuthor(Announcement announcement)
    {
        var userId = _userManager.GetUserId(User);
        return userId is not null && announcement.AuthorId == userId;
    }
}
