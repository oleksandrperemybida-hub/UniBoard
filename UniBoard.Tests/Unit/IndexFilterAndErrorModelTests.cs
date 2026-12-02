using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging.Abstractions;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using ErrorModel = UniBoard.Pages.ErrorModel;
using IndexModel = UniBoard.Pages.IndexModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 14: filtrowanie listy ogłoszeń po kategorii (logika IndexModel).</summary>
public class IndexModelCategoryFilterTests
{
    /// <summary>Kategoria A: 10 ogłoszeń, kategoria B: 3 ogłoszenia, kategoria C: pusta.</summary>
    private static async Task<(Category A, Category B, Category C)> SeedAsync(TestDb db)
    {
        await using var ctx = db.CreateContext();
        var user = TestData.MakeUser();
        var a = TestData.MakeCategory("Elektronika");
        var b = TestData.MakeCategory("Korepetycje");
        var c = TestData.MakeCategory("Wydarzenia");
        ctx.Users.Add(user);
        ctx.Categories.AddRange(a, b, c);
        await ctx.SaveChangesAsync();

        await TestData.SeedAnnouncementsAsync(ctx, user.Id, a.Id, 10);
        await TestData.SeedAnnouncementsAsync(ctx, user.Id, b.Id, 3);
        return (a, b, c);
    }

    [Fact]
    public async Task NoFilter_ShowsAllAnnouncements_AndListsAllCategoriesSortedByName()
    {
        using var db = new TestDb();
        await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx);
        await model.OnGetAsync();

        Assert.Null(model.CategoryId);
        Assert.Equal(13, model.TotalCount);
        Assert.Equal(2, model.TotalPages);
        Assert.Equal(new[] { "Elektronika", "Korepetycje", "Wydarzenia" }, model.Categories.Select(c => c.Name));
    }

    [Fact]
    public async Task Filter_ShowsOnlyChosenCategory_AndCountsOnlyThem()
    {
        using var db = new TestDb();
        var (_, b, _) = await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { CategoryId = b.Id };
        await model.OnGetAsync();

        Assert.Equal(3, model.TotalCount);
        Assert.Equal(1, model.TotalPages);
        Assert.Equal(3, model.Announcements.Count);
        Assert.All(model.Announcements, x => Assert.Equal(b.Id, x.CategoryId));
    }

    [Fact]
    public async Task Filter_PagesAreCalculatedFromFilteredCount()
    {
        using var db = new TestDb();
        var (a, _, _) = await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var page1 = new IndexModel(ctx) { CategoryId = a.Id };
        await page1.OnGetAsync(1);
        var page2 = new IndexModel(ctx) { CategoryId = a.Id };
        await page2.OnGetAsync(2);

        Assert.Equal(10, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(9, page1.Announcements.Count);
        Assert.Single(page2.Announcements);
        Assert.All(page2.Announcements, x => Assert.Equal(a.Id, x.CategoryId));
    }

    [Fact]
    public async Task Filter_PageAboveLast_IsClampedToLastPageOfFilteredResults()
    {
        using var db = new TestDb();
        var (_, b, _) = await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { CategoryId = b.Id };
        await model.OnGetAsync(5);

        Assert.Equal(1, model.CurrentPage);
        Assert.Equal(3, model.Announcements.Count);
    }

    [Fact]
    public async Task Filter_KeepsNewestFirstOrder()
    {
        using var db = new TestDb();
        var (_, b, _) = await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { CategoryId = b.Id };
        await model.OnGetAsync();

        Assert.Equal(new[] { "Ogloszenie 3", "Ogloszenie 2", "Ogloszenie 1" }, model.Announcements.Select(x => x.Title));
    }

    [Fact]
    public async Task Filter_EmptyCategory_ReturnsNoItems_AndOnePage()
    {
        using var db = new TestDb();
        var (_, _, c) = await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { CategoryId = c.Id };
        await model.OnGetAsync();

        Assert.Empty(model.Announcements);
        Assert.Equal(0, model.TotalCount);
        Assert.Equal(1, model.TotalPages);
        Assert.Equal(1, model.CurrentPage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(99999)]
    public async Task Filter_UnknownCategory_ReturnsNoItems_WithoutError(int categoryId)
    {
        using var db = new TestDb();
        await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { CategoryId = categoryId };
        await model.OnGetAsync();

        Assert.Empty(model.Announcements);
        Assert.Equal(0, model.TotalCount);
    }

    [Fact]
    public async Task Filter_StillIncludesCategoryAndAuthor()
    {
        using var db = new TestDb();
        var (_, b, _) = await SeedAsync(db);
        await using var ctx = db.CreateContext();

        var model = new IndexModel(ctx) { CategoryId = b.Id };
        await model.OnGetAsync();

        Assert.All(model.Announcements, x =>
        {
            Assert.Equal("Korepetycje", x.Category!.Name);
            Assert.NotNull(x.Author);
        });
    }
}

/// <summary>Obsługa błędów 403 / 404 / 500 - logika ErrorModel (Program.cs przekierowuje tu kody statusu).</summary>
public class ErrorModelTests
{
    private static ErrorModel Build(int currentStatusCode = 200)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = currentStatusCode;
        return new ErrorModel(NullLogger<ErrorModel>.Instance)
        {
            PageContext = new PageContext { HttpContext = httpContext }
        };
    }

    [Fact]
    public void OnGet_404_ShowsNotFound()
    {
        var model = Build(currentStatusCode: 404);

        model.OnGet(404);

        Assert.Equal(404, model.ErrorStatusCode);
        Assert.Equal(404, model.Response.StatusCode);
    }

    [Fact]
    public void OnGet_403_SetsResponseStatusTo403()
    {
        var model = Build();

        model.OnGet(403);

        Assert.Equal(403, model.ErrorStatusCode);
        Assert.Equal(403, model.Response.StatusCode);
    }

    [Fact]
    public void OnGet_WithoutStatusCode_AfterAccessDeniedRedirect_Means403()
    {
        // Identity przekierowuje na /Error?ReturnUrl=... bez parametru statusCode (AccessDeniedPath)
        var model = Build(currentStatusCode: 200);

        model.OnGet(null);

        Assert.Equal(403, model.ErrorStatusCode);
        Assert.Equal(403, model.Response.StatusCode);
    }

    [Fact]
    public void OnGet_WithoutStatusCode_KeepsCurrentErrorStatus_ForUnhandledException()
    {
        var model = Build(currentStatusCode: 500);

        model.OnGet(null);

        Assert.Equal(500, model.ErrorStatusCode);
        Assert.Equal(500, model.Response.StatusCode);
    }

    [Fact]
    public void OnGet_OtherStatus_IsReportedAsGivenAndNotChangedTo403()
    {
        var model = Build(currentStatusCode: 500);

        model.OnGet(500);

        Assert.Equal(500, model.ErrorStatusCode);
        Assert.Equal(500, model.Response.StatusCode);
    }

    [Fact]
    public void OnGet_SetsRequestId()
    {
        var model = Build();

        model.OnGet(404);

        Assert.False(string.IsNullOrEmpty(model.RequestId));
        Assert.True(model.ShowRequestId);
    }
}
