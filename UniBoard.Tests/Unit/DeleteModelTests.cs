using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UniBoard.Data;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using DeleteModel = UniBoard.Pages.Announcements.DeleteModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 12: usuwanie własnego ogłoszenia - tylko autor może usunąć (logika DeleteModel).</summary>
public class DeleteModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly IServiceScope _scope;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public DeleteModelTests()
    {
        _scope = _host.CreateScope();
        _db = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        _users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _host.Dispose();
    }

    private DeleteModel Build(string? userId) => new DeleteModel(_db, _users).Attach(userId);

    private async Task<(ApplicationUser Author, Category Category, Announcement Announcement)> SeedAsync(string title = "Do usuniecia")
    {
        var (author, category) = await TestData.SeedBasicsAsync(_db);
        var announcement = TestData.MakeAnnouncement(author.Id, category.Id, title);
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();
        return (author, category, announcement);
    }

    private async Task<int> CountInDatabaseAsync()
    {
        using var scope = _host.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Announcements.CountAsync();
    }

    [Fact]
    public void DeletePage_RequiresLogin()
        => Assert.NotEmpty(typeof(DeleteModel).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));

    // ---------- OnGet (strona potwierdzenia) ----------

    [Fact]
    public async Task OnGet_UnknownId_ReturnsNotFound()
    {
        var (author, _, _) = await SeedAsync();

        var result = await Build(author.Id).OnGetAsync(99999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnGet_Author_ReturnsPage_WithAnnouncementAndCategory()
    {
        var (author, category, announcement) = await SeedAsync("Tytul do potwierdzenia");
        var model = Build(author.Id);

        var result = await model.OnGetAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.Equal("Tytul do potwierdzenia", model.Announcement.Title);
        Assert.Equal(category.Name, model.Announcement.Category!.Name);
    }

    [Fact]
    public async Task OnGet_AnotherUser_ReturnsForbid()
    {
        var (_, _, announcement) = await SeedAsync();

        Assert.IsType<ForbidResult>(await Build("ktos-inny").OnGetAsync(announcement.Id));
    }

    [Fact]
    public async Task OnGet_AnonymousPrincipal_ReturnsForbid()
    {
        var (_, _, announcement) = await SeedAsync();

        Assert.IsType<ForbidResult>(await Build(null).OnGetAsync(announcement.Id));
    }

    [Fact]
    public async Task OnGet_DoesNotDeleteAnything()
    {
        var (author, _, announcement) = await SeedAsync();

        await Build(author.Id).OnGetAsync(announcement.Id);

        Assert.Equal(1, await CountInDatabaseAsync());
    }

    // ---------- OnPost (właściwe usunięcie) ----------

    [Fact]
    public async Task OnPost_Author_DeletesAnnouncement_AndRedirectsToList()
    {
        var (author, _, announcement) = await SeedAsync();
        var model = Build(author.Id);

        var result = await model.OnPostAsync(announcement.Id);

        var redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("/Index", redirect.PageName);
        Assert.Equal("Ogłoszenie zostało usunięte.", model.TempData["Message"]);
        Assert.Equal(0, await CountInDatabaseAsync());
    }

    [Fact]
    public async Task OnPost_Author_DeletesOnlyTheChosenAnnouncement()
    {
        var (author, category, first) = await SeedAsync("Pierwsze");
        var second = TestData.MakeAnnouncement(author.Id, category.Id, "Drugie");
        _db.Announcements.Add(second);
        await _db.SaveChangesAsync();

        await Build(author.Id).OnPostAsync(first.Id);

        using var scope = _host.CreateScope();
        var titles = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Announcements.Select(a => a.Title).ToListAsync();
        Assert.Equal(new[] { "Drugie" }, titles);
    }

    [Fact]
    public async Task OnPost_Author_DoesNotDeleteCategoryOrUser()
    {
        var (author, category, announcement) = await SeedAsync();

        await Build(author.Id).OnPostAsync(announcement.Id);

        using var scope = _host.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await db.Categories.AnyAsync(c => c.Id == category.Id));
        Assert.True(await db.Users.AnyAsync(u => u.Id == author.Id));
    }

    [Fact]
    public async Task OnPost_UnknownId_ReturnsNotFound()
    {
        var (author, _, _) = await SeedAsync();

        var result = await Build(author.Id).OnPostAsync(99999);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(1, await CountInDatabaseAsync());
    }

    [Fact]
    public async Task OnPost_AnotherUser_ReturnsForbid_AndDeletesNothing()
    {
        var (_, _, announcement) = await SeedAsync();

        var result = await Build("ktos-inny").OnPostAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Equal(1, await CountInDatabaseAsync());
    }

    [Fact]
    public async Task OnPost_AnonymousPrincipal_ReturnsForbid_AndDeletesNothing()
    {
        var (_, _, announcement) = await SeedAsync();

        var result = await Build(null).OnPostAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Equal(1, await CountInDatabaseAsync());
    }
}
