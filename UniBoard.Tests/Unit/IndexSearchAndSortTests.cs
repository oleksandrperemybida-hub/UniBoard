using UniBoard.Models;
using UniBoard.Tests.Helpers;
using IndexModel = UniBoard.Pages.IndexModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 19: wyszukiwanie po słowach kluczowych oraz sortowanie po dacie i cenie (logika IndexModel).</summary>
public class IndexSearchAndSortTests
{
    private static async Task<(Category CatA, Category CatB)> SeedSampleBoardAsync(TestDb db)
    {
        await using var ctx = db.CreateContext();
        var user = TestData.MakeUser();
        var catA = TestData.MakeCategory("Elektronika");
        var catB = TestData.MakeCategory("Sport");
        ctx.Users.Add(user);
        ctx.Categories.AddRange(catA, catB);
        await ctx.SaveChangesAsync();

        var baseDate = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);

        ctx.Announcements.AddRange(
            new Announcement
            {
                Title = "Laptop Dell XPS",
                Description = "Szybki komputer dla studenta informatyki",
                Price = 2500m,
                Contact = "a@uni.pl",
                CategoryId = catA.Id,
                AuthorId = user.Id,
                CreatedAt = baseDate.AddDays(1)
            },
            new Announcement
            {
                Title = "Rower górski Kross",
                Description = "Świetny stan, idealny na uczelnię",
                Price = 900m,
                Contact = "b@uni.pl",
                CategoryId = catB.Id,
                AuthorId = user.Id,
                CreatedAt = baseDate.AddDays(2)
            },
            new Announcement
            {
                Title = "Notatki z baz danych",
                Description = "Oddam za darmo materiały na egzamin z SQL",
                Price = null,
                Contact = "c@uni.pl",
                CategoryId = catA.Id,
                AuthorId = user.Id,
                CreatedAt = baseDate.AddDays(3)
            },
            new Announcement
            {
                Title = "Kask rowerowy",
                Description = "Nowy kask górski rozmiar M",
                Price = 150m,
                Contact = "d@uni.pl",
                CategoryId = catB.Id,
                AuthorId = user.Id,
                CreatedAt = baseDate.AddDays(4)
            },
            new Announcement
            {
                Title = "Kabel HDMI",
                Description = "Długi kabel do laptopa za zero złotych",
                Price = 0m,
                Contact = "e@uni.pl",
                CategoryId = catA.Id,
                AuthorId = user.Id,
                CreatedAt = baseDate.AddDays(5)
            });

        await ctx.SaveChangesAsync();
        return (catA, catB);
    }

    // ---------- Wyszukiwanie po słowach kluczowych ----------

    [Fact]
    public async Task Search_MatchesTitle_CaseInsensitive()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SearchQuery = "LAPTOP" };
        await model.OnGetAsync();

        Assert.Equal(2, model.TotalCount);
        Assert.Contains(model.Announcements, a => a.Title == "Laptop Dell XPS");
        Assert.Contains(model.Announcements, a => a.Title == "Kabel HDMI"); // "laptopa" w opisie
    }

    [Fact]
    public async Task Search_MatchesDescription()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SearchQuery = "egzamin" };
        await model.OnGetAsync();

        var item = Assert.Single(model.Announcements);
        Assert.Equal("Notatki z baz danych", item.Title);
    }

    [Fact]
    public async Task Search_MultipleKeywords_RequiresAllKeywords()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SearchQuery = "kask rozmiar" };
        await model.OnGetAsync();

        var item = Assert.Single(model.Announcements);
        Assert.Equal("Kask rowerowy", item.Title);
    }

    [Fact]
    public async Task Search_WhitespaceOnly_ReturnsAllAnnouncements()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SearchQuery = "   " };
        await model.OnGetAsync();

        Assert.Equal(5, model.TotalCount);
        Assert.False(model.HasActiveFilters);
    }

    [Fact]
    public async Task Search_NoMatches_ReturnsEmptyAndOnePage()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SearchQuery = "nieistniejace_slowo_xyz" };
        await model.OnGetAsync();

        Assert.Empty(model.Announcements);
        Assert.Equal(0, model.TotalCount);
        Assert.Equal(1, model.TotalPages);
        Assert.Equal(1, model.CurrentPage);
    }

    [Fact]
    public async Task Search_CombinesWithCategoryFilter()
    {
        using var db = new TestDb();
        var (_, catSport) = await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx)
        {
            CategoryId = catSport.Id,
            SearchQuery = "rower"
        };
        await model.OnGetAsync();

        Assert.Equal(2, model.TotalCount);
        Assert.All(model.Announcements, a => Assert.Equal(catSport.Id, a.CategoryId));
    }

    // ---------- Sortowanie po dacie i cenie ----------

    [Fact]
    public async Task Sort_DateAsc_OrdersOldestFirst()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SortBy = IndexModel.SortDateAsc };
        await model.OnGetAsync();

        Assert.Equal(
            new[] { "Laptop Dell XPS", "Rower górski Kross", "Notatki z baz danych", "Kask rowerowy", "Kabel HDMI" },
            model.Announcements.Select(a => a.Title));
    }

    [Fact]
    public async Task Sort_DateDesc_OrdersNewestFirst()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SortBy = IndexModel.SortDateDesc };
        await model.OnGetAsync();

        Assert.Equal(
            new[] { "Kabel HDMI", "Kask rowerowy", "Notatki z baz danych", "Rower górski Kross", "Laptop Dell XPS" },
            model.Announcements.Select(a => a.Title));
    }

    [Fact]
    public async Task Sort_PriceAsc_OrdersFreeThenCheapestToMostExpensive()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SortBy = IndexModel.SortPriceAsc };
        await model.OnGetAsync();

        Assert.Equal(
            new[] { "Kabel HDMI", "Notatki z baz danych", "Kask rowerowy", "Rower górski Kross", "Laptop Dell XPS" },
            model.Announcements.Select(a => a.Title));
    }

    [Fact]
    public async Task Sort_PriceDesc_OrdersMostExpensiveToCheapestThenFree()
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SortBy = IndexModel.SortPriceDesc };
        await model.OnGetAsync();

        Assert.Equal(
            new[] { "Laptop Dell XPS", "Rower górski Kross", "Kask rowerowy", "Kabel HDMI", "Notatki z baz danych" },
            model.Announcements.Select(a => a.Title));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid_sort")]
    public async Task Sort_UnknownOrEmpty_FallsBackToNewestFirst(string? sortBy)
    {
        using var db = new TestDb();
        await SeedSampleBoardAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { SortBy = sortBy };
        await model.OnGetAsync();

        Assert.Equal(IndexModel.SortDateDesc, model.EffectiveSortBy);
        Assert.Equal("Kabel HDMI", model.Announcements[0].Title);
    }

    [Fact]
    public async Task HasActiveFilters_ReflectsSearchCategoryAndNonDefaultSort()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        Assert.False(new IndexModel(ctx).HasActiveFilters);
        Assert.False(new IndexModel(ctx) { SortBy = IndexModel.SortDateDesc }.HasActiveFilters);
        Assert.True(new IndexModel(ctx) { SearchQuery = "rower" }.HasActiveFilters);
        Assert.True(new IndexModel(ctx) { CategoryId = 1 }.HasActiveFilters);
        Assert.True(new IndexModel(ctx) { SortBy = IndexModel.SortPriceAsc }.HasActiveFilters);
    }
}
