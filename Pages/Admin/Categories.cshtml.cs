using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;

namespace UniBoard.Pages.Admin;

// Task 16: Zarządzanie kategoriami przez administratora (dodawanie, edycja, usuwanie)
[Authorize(Roles = AppRoles.Administrator)]
public class CategoriesModel : PageModel
{
    private readonly ApplicationDbContext _context;

    public CategoriesModel(ApplicationDbContext context)
    {
        _context = context;
    }

    public IList<CategoryRow> Categories { get; private set; } = new List<CategoryRow>();

    [BindProperty]
    public CreateCategoryInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync()
    {
        await LoadCategoriesAsync();
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        var trimmedName = Input.Name?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(trimmedName))
        {
            ModelState.AddModelError("Input.Name", "Nazwa kategorii jest wymagana.");
        }
        else if (trimmedName.Length > 50)
        {
            ModelState.AddModelError("Input.Name", "Nazwa kategorii może mieć maksymalnie 50 znaków.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync();
            return Page();
        }

        var normalized = trimmedName.ToLower();
        var exists = await _context.Categories.AnyAsync(c => c.Name.ToLower() == normalized);
        if (exists)
        {
            ModelState.AddModelError("Input.Name", $"Kategoria o nazwie „{trimmedName}” już istnieje.");
            await LoadCategoriesAsync();
            return Page();
        }

        var category = new Category { Name = trimmedName };
        _context.Categories.Add(category);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("Input.Name", $"Kategoria o nazwie „{trimmedName}” już istnieje.");
            await LoadCategoriesAsync();
            return Page();
        }

        StatusMessage = $"Kategoria „{category.Name}” została dodana.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditAsync(int id, string? editName)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        var trimmedName = editName?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmedName))
        {
            ErrorMessage = "Nazwa kategorii jest wymagana.";
            return RedirectToPage();
        }

        if (trimmedName.Length > 50)
        {
            ErrorMessage = "Nazwa kategorii może mieć maksymalnie 50 znaków.";
            return RedirectToPage();
        }

        var normalized = trimmedName.ToLower();
        var exists = await _context.Categories
            .AnyAsync(c => c.Id != id && c.Name.ToLower() == normalized);
        if (exists)
        {
            ErrorMessage = $"Kategoria o nazwie „{trimmedName}” już istnieje.";
            return RedirectToPage();
        }

        category.Name = trimmedName;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ErrorMessage = $"Kategoria o nazwie „{trimmedName}” już istnieje.";
            return RedirectToPage();
        }

        StatusMessage = $"Nazwa kategorii została zmieniona na „{category.Name}”.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        var announcementsCount = await _context.Announcements.CountAsync(a => a.CategoryId == id);
        if (announcementsCount > 0)
        {
            ErrorMessage = $"Nie można usunąć kategorii „{category.Name}”, ponieważ jest przypisana do ogłoszeń ({announcementsCount}).";
            return RedirectToPage();
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync();

        StatusMessage = $"Kategoria „{category.Name}” została usunięta.";
        return RedirectToPage();
    }

    private async Task LoadCategoriesAsync()
    {
        Categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryRow(c.Id, c.Name, c.Announcements.Count))
            .ToListAsync();
    }

    public sealed record CategoryRow(int Id, string Name, int AnnouncementsCount);

    public class CreateCategoryInput
    {
        [Required(ErrorMessage = "Nazwa kategorii jest wymagana.")]
        [StringLength(50, ErrorMessage = "Nazwa kategorii może mieć maksymalnie 50 znaków.")]
        [Display(Name = "Nazwa kategorii")]
        public string Name { get; set; } = string.Empty;
    }
}
