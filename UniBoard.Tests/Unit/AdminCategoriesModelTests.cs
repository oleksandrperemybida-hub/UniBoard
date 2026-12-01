using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Models;
using UniBoard.Pages.Admin;
using UniBoard.Tests.Helpers;

namespace UniBoard.Tests.Unit;

/// <summary>Task 16: zarządzanie kategoriami przez administratora (logika CategoriesModel).</summary>
public class AdminCategoriesModelTests
{
    [Fact]
    public async Task OnGet_LoadsCategoriesOrderedByName_WithAnnouncementCounts()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var user = TestData.MakeUser();
        var catB = TestData.MakeCategory("Sport");
        var catA = TestData.MakeCategory("Elektronika");
        ctx.Users.Add(user);
        ctx.Categories.AddRange(catB, catA);
        await ctx.SaveChangesAsync();

        await TestData.SeedAnnouncementsAsync(ctx, user.Id, catA.Id, 2);

        var model = new CategoriesModel(ctx);
        await model.OnGetAsync();

        Assert.Equal(2, model.Categories.Count);
        Assert.Equal("Elektronika", model.Categories[0].Name);
        Assert.Equal(2, model.Categories[0].AnnouncementsCount);
        Assert.Equal("Sport", model.Categories[1].Name);
        Assert.Equal(0, model.Categories[1].AnnouncementsCount);
    }

    [Fact]
    public async Task OnPostCreate_ValidName_SavesTrimmedCategory_AndRedirects()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var model = new CategoriesModel(ctx)
        {
            Input = new CategoriesModel.CreateCategoryInput { Name = "  Sport i rekreacja  " }
        };

        var result = await model.OnPostCreateAsync();

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Contains("Sport i rekreacja", model.StatusMessage);

        var saved = await ctx.Categories.SingleAsync();
        Assert.Equal("Sport i rekreacja", saved.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task OnPostCreate_EmptyOrWhitespace_ReturnsPageWithError_AndSavesNothing(string name)
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var model = new CategoriesModel(ctx)
        {
            Input = new CategoriesModel.CreateCategoryInput { Name = name }
        };

        var result = await model.OnPostCreateAsync();

        Assert.IsType<PageResult>(result);
        Assert.False(model.ModelState.IsValid);
        Assert.Equal(0, await ctx.Categories.CountAsync());
    }

    [Fact]
    public async Task OnPostCreate_TooLongName_ReturnsPageWithError_AndSavesNothing()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var model = new CategoriesModel(ctx)
        {
            Input = new CategoriesModel.CreateCategoryInput { Name = new string('A', 51) }
        };

        var result = await model.OnPostCreateAsync();

        Assert.IsType<PageResult>(result);
        Assert.False(model.ModelState.IsValid);
        Assert.Equal(0, await ctx.Categories.CountAsync());
    }

    [Theory]
    [InlineData("Elektronika")]
    [InlineData("elektronika")]
    [InlineData("  ELEKTRONIKA  ")]
    public async Task OnPostCreate_DuplicateName_CaseInsensitive_IsRejected(string duplicateName)
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        ctx.Categories.Add(TestData.MakeCategory("Elektronika"));
        await ctx.SaveChangesAsync();

        var model = new CategoriesModel(ctx)
        {
            Input = new CategoriesModel.CreateCategoryInput { Name = duplicateName }
        };

        var result = await model.OnPostCreateAsync();

        Assert.IsType<PageResult>(result);
        Assert.False(model.ModelState.IsValid);
        Assert.Equal(1, await ctx.Categories.CountAsync());
    }

    [Fact]
    public async Task OnPostEdit_ValidName_UpdatesCategory()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var cat = TestData.MakeCategory("Stara nazwa");
        ctx.Categories.Add(cat);
        await ctx.SaveChangesAsync();

        var model = new CategoriesModel(ctx);
        var result = await model.OnPostEditAsync(cat.Id, "  Nowa nazwa  ");

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Contains("Nowa nazwa", model.StatusMessage);

        var updated = await ctx.Categories.FindAsync(cat.Id);
        Assert.Equal("Nowa nazwa", updated!.Name);
    }

    [Fact]
    public async Task OnPostEdit_UnknownId_ReturnsNotFound()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var model = new CategoriesModel(ctx);
        var result = await model.OnPostEditAsync(999, "Nowa nazwa");

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnPostEdit_DuplicateOfAnotherCategory_IsRejected()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var cat1 = TestData.MakeCategory("Elektronika");
        var cat2 = TestData.MakeCategory("Sport");
        ctx.Categories.AddRange(cat1, cat2);
        await ctx.SaveChangesAsync();

        var model = new CategoriesModel(ctx);
        var result = await model.OnPostEditAsync(cat2.Id, "elektronika");

        Assert.IsType<RedirectToPageResult>(result);
        Assert.NotNull(model.ErrorMessage);

        var unchanged = await ctx.Categories.FindAsync(cat2.Id);
        Assert.Equal("Sport", unchanged!.Name);
    }

    [Fact]
    public async Task OnPostDelete_EmptyCategory_DeletesSuccessfully()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var cat = TestData.MakeCategory("Do usunięcia");
        ctx.Categories.Add(cat);
        await ctx.SaveChangesAsync();

        var model = new CategoriesModel(ctx);
        var result = await model.OnPostDeleteAsync(cat.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Contains("Do usunięcia", model.StatusMessage);
        Assert.Equal(0, await ctx.Categories.CountAsync());
    }

    [Fact]
    public async Task OnPostDelete_CategoryWithAnnouncements_IsBlocked()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var user = TestData.MakeUser();
        var cat = TestData.MakeCategory("Książki");
        ctx.Users.Add(user);
        ctx.Categories.Add(cat);
        await ctx.SaveChangesAsync();
        await TestData.SeedAnnouncementsAsync(ctx, user.Id, cat.Id, 2);

        var model = new CategoriesModel(ctx);
        var result = await model.OnPostDeleteAsync(cat.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.NotNull(model.ErrorMessage);
        Assert.Contains("Książki", model.ErrorMessage);
        Assert.Equal(1, await ctx.Categories.CountAsync());
    }

    [Fact]
    public async Task OnPostDelete_UnknownId_ReturnsNotFound()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var model = new CategoriesModel(ctx);
        var result = await model.OnPostDeleteAsync(999);

        Assert.IsType<NotFoundResult>(result);
    }
}
