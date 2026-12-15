using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UniBoard.Data;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using IndexModel = UniBoard.Pages.IndexModel;
using MyAnnouncementsModel = UniBoard.Pages.MyAnnouncementsModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 21: panel "Moje ogłoszenia" - lista własnych ogłoszeń i oznaczanie jako nieaktualne.</summary>
public class MyAnnouncementsModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly IServiceScope _scope;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public MyAnnouncementsModelTests()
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

    private MyAnnouncementsModel Build(string? userId) => new MyAnnouncementsModel(_db, _users).Attach(userId);

    private async Task<Announcement> AddAsync(string authorId, int categoryId, string title, DateTime createdAt, bool outdated = false)
    {
        var announcement = TestData.MakeAnnouncement(authorId, categoryId, title, createdAt);
        announcement.IsOutdated = outdated;
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();
        return announcement;
    }

    private async Task<bool> IsOutdatedInDatabaseAsync(int id)
    {
        using var scope = _host.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.Announcements.AsNoTracking().SingleAsync(a => a.Id == id)).IsOutdated;
    }

    [Fact]
    public void MyAnnouncementsPage_RequiresLogin()
        => Assert.NotEmpty(typeof(MyAnnouncementsModel).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));

    [Fact]
    public void NewAnnouncement_IsNotOutdatedByDefault()
        => Assert.False(new Announcement().IsOutdated);

    // ---------- OnGet ----------

    [Fact]
    public async Task OnGet_ShowsOnlyOwnAnnouncements_ActiveFirst_ThenNewest()
    {
        var (me, category) = await TestData.SeedBasicsAsync(_db);
        var other = TestData.MakeUser();
        _db.Users.Add(other);
        await _db.SaveChangesAsync();

        var t = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        await AddAsync(me.Id, category.Id, "Stare aktualne", t);
        await AddAsync(me.Id, category.Id, "Nieaktualne najnowsze", t.AddHours(3), outdated: true);
        await AddAsync(me.Id, category.Id, "Nowe aktualne", t.AddHours(2));
        await AddAsync(other.Id, category.Id, "Cudze", t.AddHours(1));

        var model = Build(me.Id);
        var result = await model.OnGetAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal(new[] { "Nowe aktualne", "Stare aktualne", "Nieaktualne najnowsze" },
            model.Announcements.Select(a => a.Title));
        Assert.Equal(2, model.ActiveCount);
        Assert.Equal(1, model.OutdatedCount);
    }

    [Fact]
    public async Task OnGet_NoAnnouncements_ReturnsEmptyList()
    {
        var (me, _) = await TestData.SeedBasicsAsync(_db);

        var model = Build(me.Id);
        await model.OnGetAsync();

        Assert.Empty(model.Announcements);
    }

    [Fact]
    public async Task OnGet_AnonymousPrincipal_ReturnsChallenge()
        => Assert.IsType<ChallengeResult>(await Build(null).OnGetAsync());

    // ---------- oznaczanie jako nieaktualne / przywracanie ----------

    [Fact]
    public async Task MarkOutdated_Author_SetsFlag_AndRedirectsBackToPanel()
    {
        var (me, category) = await TestData.SeedBasicsAsync(_db);
        var announcement = await AddAsync(me.Id, category.Id, "Rower", DateTime.UtcNow);
        var model = Build(me.Id);

        var result = await model.OnPostMarkOutdatedAsync(announcement.Id);

        var redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Null(redirect.PageName);
        Assert.True(await IsOutdatedInDatabaseAsync(announcement.Id));
        Assert.Contains("nieaktualne", (string)model.TempData["Message"]!);
    }

    [Fact]
    public async Task Restore_Author_ClearsFlag()
    {
        var (me, category) = await TestData.SeedBasicsAsync(_db);
        var announcement = await AddAsync(me.Id, category.Id, "Rower", DateTime.UtcNow, outdated: true);
        var model = Build(me.Id);

        var result = await model.OnPostRestoreAsync(announcement.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.False(await IsOutdatedInDatabaseAsync(announcement.Id));
        Assert.Contains("znowu aktualne", (string)model.TempData["Message"]!);
    }

    [Fact]
    public async Task MarkOutdated_AnotherUser_ReturnsForbid_AndChangesNothing()
    {
        var (me, category) = await TestData.SeedBasicsAsync(_db);
        var announcement = await AddAsync(me.Id, category.Id, "Rower", DateTime.UtcNow);

        var result = await Build("ktos-inny").OnPostMarkOutdatedAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.False(await IsOutdatedInDatabaseAsync(announcement.Id));
    }

    [Fact]
    public async Task Restore_AnonymousPrincipal_ReturnsForbid_AndChangesNothing()
    {
        var (me, category) = await TestData.SeedBasicsAsync(_db);
        var announcement = await AddAsync(me.Id, category.Id, "Rower", DateTime.UtcNow, outdated: true);

        var result = await Build(null).OnPostRestoreAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.True(await IsOutdatedInDatabaseAsync(announcement.Id));
    }

    [Fact]
    public async Task MarkOutdated_UnknownId_ReturnsNotFound()
    {
        var (me, _) = await TestData.SeedBasicsAsync(_db);

        Assert.IsType<NotFoundResult>(await Build(me.Id).OnPostMarkOutdatedAsync(99999));
    }

    // ---------- strona główna ----------

    [Fact]
    public async Task Index_HidesOutdatedAnnouncements()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (author, category) = await TestData.SeedBasicsAsync(ctx);
        var visible = TestData.MakeAnnouncement(author.Id, category.Id, "Widoczne");
        var hidden = TestData.MakeAnnouncement(author.Id, category.Id, "Ukryte");
        hidden.IsOutdated = true;
        ctx.Announcements.AddRange(visible, hidden);
        await ctx.SaveChangesAsync();

        var model = new IndexModel(ctx);
        await model.OnGetAsync();

        Assert.Equal(new[] { "Widoczne" }, model.Announcements.Select(a => a.Title));
        Assert.Equal(1, model.TotalCount);
    }
}
