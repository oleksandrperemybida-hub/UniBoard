using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniBoard.Models;
using UniBoard.Pages.Admin;
using UniBoard.Tests.Helpers;
using AdminIndexModel = UniBoard.Pages.Admin.IndexModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 15: administrator zarządza (przegląda i usuwa) wszystkie ogłoszenia - logika Admin/IndexModel.</summary>
public class AdminAnnouncementsModelTests
{
    [Fact]
    public void AdminPages_RequireAdministratorRole()
    {
        foreach (var type in new[] { typeof(AdminIndexModel), typeof(CategoriesModel) })
        {
            var attribute = Assert.Single(type.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .Cast<AuthorizeAttribute>());
            Assert.Equal(AppRoles.Administrator, attribute.Roles);
        }
    }

    [Fact]
    public async Task OnGet_EmptyDatabase_ReturnsEmptyList()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var model = new AdminIndexModel(ctx);
        await model.OnGetAsync();

        Assert.Empty(model.Announcements);
    }

    [Fact]
    public async Task OnGet_ReturnsAllAnnouncements_NewestFirst_WithCategoryAndAuthor()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (user, cat) = await TestData.SeedBasicsAsync(ctx);
        var second = TestData.MakeUser(email: "drugi@test.pl");
        ctx.Users.Add(second);
        await ctx.SaveChangesAsync();
        await TestData.SeedAnnouncementsAsync(ctx, user.Id, cat.Id, 12);      // więcej niż jedna strona listy publicznej
        ctx.Announcements.Add(TestData.MakeAnnouncement(second.Id, cat.Id, "Od drugiego", new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        await ctx.SaveChangesAsync();

        var model = new AdminIndexModel(ctx);
        await model.OnGetAsync();

        Assert.Equal(13, model.Announcements.Count);                          // panel admina nie ma limitu 9
        Assert.Equal("Od drugiego", model.Announcements[0].Title);            // najnowsze na górze
        Assert.All(model.Announcements, a =>
        {
            Assert.NotNull(a.Category);
            Assert.NotNull(a.Author);
        });
        Assert.Contains(model.Announcements, a => a.Author!.Id == second.Id); // ogłoszenia różnych autorów
    }

    [Fact]
    public async Task OnPostDelete_RemovesAnyAuthorsAnnouncement_AndRedirects()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (user, cat) = await TestData.SeedBasicsAsync(ctx);
        var announcement = TestData.MakeAnnouncement(user.Id, cat.Id, "Cudze ogloszenie");
        ctx.Announcements.Add(announcement);
        await ctx.SaveChangesAsync();

        var model = new AdminIndexModel(ctx);
        var result = await model.OnPostDeleteAsync(announcement.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.False(string.IsNullOrWhiteSpace(model.StatusMessage));
        await using var fresh = db.CreateContext();
        Assert.Empty(fresh.Announcements);
    }

    [Fact]
    public async Task OnPostDelete_RemovesOnlyTheChosenAnnouncement_AndKeepsCategoryAndUser()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (user, cat) = await TestData.SeedBasicsAsync(ctx);
        var keep = TestData.MakeAnnouncement(user.Id, cat.Id, "Zostaje");
        var remove = TestData.MakeAnnouncement(user.Id, cat.Id, "Do usuniecia");
        ctx.Announcements.AddRange(keep, remove);
        await ctx.SaveChangesAsync();

        await new AdminIndexModel(ctx).OnPostDeleteAsync(remove.Id);

        await using var fresh = db.CreateContext();
        Assert.Equal(new[] { "Zostaje" }, await fresh.Announcements.Select(a => a.Title).ToListAsync());
        Assert.Equal(1, await fresh.Categories.CountAsync());
        Assert.Equal(1, await fresh.Users.CountAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99999)]
    public async Task OnPostDelete_UnknownId_ReturnsNotFound(int id)
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var result = await new AdminIndexModel(ctx).OnPostDeleteAsync(id);

        Assert.IsType<NotFoundResult>(result);
    }
}
