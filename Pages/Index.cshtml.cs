using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;

namespace UniBoard.Pages
{
    // Task 8 + Task 14 + Task 19: Lista ogłoszeń w formie kart - stronicowanie, filtrowanie po kategorii, wyszukiwanie i sortowanie
    public class IndexModel : PageModel
    {
        public const int PageSize = 9;

        public const string SortDateDesc = "date_desc";
        public const string SortDateAsc = "date_asc";
        public const string SortPriceAsc = "price_asc";
        public const string SortPriceDesc = "price_desc";

        private readonly ApplicationDbContext _context;

        public IndexModel(ApplicationDbContext context)
        {
            _context = context;
        }

        public IList<Announcement> Announcements { get; private set; } = new List<Announcement>();
        public IList<Category> Categories { get; private set; } = new List<Category>();

        [BindProperty(SupportsGet = true)]
        public int? CategoryId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? SearchQuery { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? SortBy { get; set; }

        public string EffectiveSortBy => SortBy switch
        {
            SortDateAsc => SortDateAsc,
            SortPriceAsc => SortPriceAsc,
            SortPriceDesc => SortPriceDesc,
            _ => SortDateDesc
        };

        public bool HasActiveFilters =>
            CategoryId.HasValue ||
            !string.IsNullOrWhiteSpace(SearchQuery) ||
            EffectiveSortBy != SortDateDesc;

        public int CurrentPage { get; private set; } = 1;
        public int TotalPages { get; private set; } = 1;
        public int TotalCount { get; private set; }

        public async Task OnGetAsync([FromQuery] int strona = 1)
        {
            // Pobieramy wszystkie kategorie do listy rozwijanej filtra
            Categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            // Budujemy zapytanie bazowe
            // Task 21: ogłoszenia oznaczone przez autora jako nieaktualne nie są pokazywane na liście
            var query = _context.Announcements
                .AsNoTracking()
                .Where(a => !a.IsOutdated)
                .AsQueryable();

            // Filtrujemy po kategorii, jeśli użytkownik wybrał konkretną kategorię
            if (CategoryId.HasValue)
            {
                query = query.Where(a => a.CategoryId == CategoryId.Value);
            }

            // Wyszukiwanie po słowach kluczowych w tytule i opisie (Task 19)
            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                var keywords = SearchQuery.Trim()
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries);

                foreach (var keyword in keywords)
                {
                    var term = keyword.ToLower();
                    query = query.Where(a =>
                        a.Title.ToLower().Contains(term) ||
                        a.Description.ToLower().Contains(term));
                }
            }

            // Liczymy łączną liczbę ogłoszeń już po uwzględnieniu filtrów i wyszukiwania
            TotalCount = await query.CountAsync();
            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
            CurrentPage = Math.Clamp(strona, 1, TotalPages);

            // Sortowanie po dacie lub cenie (Task 19)
            var orderedQuery = EffectiveSortBy switch
            {
                SortDateAsc => query
                    .OrderBy(a => a.CreatedAt)
                    .ThenBy(a => a.Id),
                SortPriceAsc => query
                    .OrderBy(a => (double)(a.Price ?? 0m))
                    .ThenByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id),
                SortPriceDesc => query
                    .OrderByDescending(a => (double)(a.Price ?? 0m))
                    .ThenByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id),
                _ => query
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
            };

            Announcements = await orderedQuery
                .Include(a => a.Category)
                .Include(a => a.Author)
                .Skip((CurrentPage - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();
        }

        public static string Shorten(string text, int max = 120)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= max) return text;
            return text[..max].TrimEnd() + "…";
        }

        public static string AuthorName(ApplicationUser? author)
        {
            if (author is null) return "Użytkownik";
            if (!string.IsNullOrWhiteSpace(author.FirstName)) return author.FirstName;
            var login = author.UserName ?? author.Email ?? "Użytkownik";
            var at = login.IndexOf('@');
            return at > 0 ? login[..at] : login;
        }
    }
}
