using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UniBoard.Data;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using ReportModel = UniBoard.Pages.Announcements.ReportModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 23: zgłaszanie ogłoszeń przez użytkownika (logika Announcements/ReportModel).</summary>
public class ReportModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly IServiceScope _scope;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public ReportModelTests()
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

    private ReportModel Build(string? userId) => new ReportModel(_db, _users).Attach(userId);

    private async Task<(ApplicationUser Author, ApplicationUser Reporter, Announcement Announcement)> SeedAsync()
    {
        var (author, category) = await TestData.SeedBasicsAsync(_db);
        var reporter = TestData.MakeUser(email: "zglaszajacy@test.pl");
        _db.Users.Add(reporter);
        var announcement = TestData.MakeAnnouncement(author.Id, category.Id, "Podejrzane ogloszenie");
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();
        return (author, reporter, announcement);
    }

    private async Task<List<Report>> ReportsInDatabaseAsync()
    {
        using var scope = _host.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Reports.AsNoTracking().ToListAsync();
    }

    [Fact]
    public void ReportPage_RequiresLogin()
    {
        Assert.Single(typeof(ReportModel).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));
    }

    [Fact]
    public async Task OnGet_MissingAnnouncement_ReturnsNotFound()
    {
        var (_, reporter, _) = await SeedAsync();

        var result = await Build(reporter.Id).OnGetAsync(999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnGet_OtherUser_ShowsForm()
    {
        var (_, reporter, announcement) = await SeedAsync();

        var model = Build(reporter.Id);
        var result = await model.OnGetAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.Equal("Podejrzane ogloszenie", model.Announcement.Title);
        Assert.False(model.AlreadyReported);
    }

    [Fact]
    public async Task OnGet_Author_IsForbidden()
    {
        var (author, _, announcement) = await SeedAsync();

        var result = await Build(author.Id).OnGetAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task OnPost_ValidReport_IsSaved_AndRedirectsToDetails()
    {
        var (_, reporter, announcement) = await SeedAsync();
        var model = Build(reporter.Id);
        model.Input = new ReportModel.ReportInput { Reason = ReportReason.Spam, Comment = "  Link do dziwnej strony  " };

        var result = await model.OnPostAsync(announcement.Id);

        var redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("./Details", redirect.PageName);
        Assert.Equal(announcement.Id, redirect.RouteValues!["id"]);
        Assert.NotNull(model.TempData["Message"]);

        var report = Assert.Single(await ReportsInDatabaseAsync());
        Assert.Equal(announcement.Id, report.AnnouncementId);
        Assert.Equal(reporter.Id, report.ReporterId);
        Assert.Equal(ReportReason.Spam, report.Reason);
        Assert.Equal("Link do dziwnej strony", report.Comment);   // komentarz przycięty
        Assert.False(report.IsResolved);                          // nowe zgłoszenie
    }

    [Fact]
    public async Task OnPost_EmptyComment_IsSavedAsNull()
    {
        var (_, reporter, announcement) = await SeedAsync();
        var model = Build(reporter.Id);
        model.Input = new ReportModel.ReportInput { Reason = ReportReason.Outdated, Comment = "   " };

        await model.OnPostAsync(announcement.Id);

        Assert.Null(Assert.Single(await ReportsInDatabaseAsync()).Comment);
    }

    [Fact]
    public async Task OnPost_MissingReason_ReturnsPage_AndSavesNothing()
    {
        var (_, reporter, announcement) = await SeedAsync();
        var model = Build(reporter.Id);
        model.Input = new ReportModel.ReportInput { Reason = null };
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.True(model.ModelState.ContainsKey("Input.Reason"));
        Assert.Empty(await ReportsInDatabaseAsync());
    }

    [Fact]
    public async Task OnPost_TooLongComment_IsInvalid()
    {
        var (_, reporter, announcement) = await SeedAsync();
        var model = Build(reporter.Id);
        model.Input = new ReportModel.ReportInput { Reason = ReportReason.Other, Comment = new string('x', 501) };
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.Empty(await ReportsInDatabaseAsync());
    }

    [Fact]
    public async Task OnPost_Author_IsForbidden_AndSavesNothing()
    {
        var (author, _, announcement) = await SeedAsync();
        var model = Build(author.Id);
        model.Input = new ReportModel.ReportInput { Reason = ReportReason.Spam };

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Empty(await ReportsInDatabaseAsync());
    }

    [Fact]
    public async Task OnPost_SecondReportBySameUser_IsNotDuplicated()
    {
        var (_, reporter, announcement) = await SeedAsync();
        var first = Build(reporter.Id);
        first.Input = new ReportModel.ReportInput { Reason = ReportReason.Spam };
        await first.OnPostAsync(announcement.Id);

        var second = Build(reporter.Id);
        second.Input = new ReportModel.ReportInput { Reason = ReportReason.Fraud };
        var result = await second.OnPostAsync(announcement.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Single(await ReportsInDatabaseAsync());

        var get = Build(reporter.Id);
        await get.OnGetAsync(announcement.Id);
        Assert.True(get.AlreadyReported);
    }

    [Fact]
    public async Task DifferentUsers_CanReportSameAnnouncement()
    {
        var (_, reporter, announcement) = await SeedAsync();
        var other = TestData.MakeUser(email: "drugi-zglaszajacy@test.pl");
        _db.Users.Add(other);
        await _db.SaveChangesAsync();

        foreach (var userId in new[] { reporter.Id, other.Id })
        {
            var model = Build(userId);
            model.Input = new ReportModel.ReportInput { Reason = ReportReason.Spam };
            await model.OnPostAsync(announcement.Id);
        }

        Assert.Equal(2, (await ReportsInDatabaseAsync()).Count);
    }

    [Fact]
    public void ReportReason_HasPolishDisplayNames()
    {
        foreach (var reason in Enum.GetValues<ReportReason>())
        {
            Assert.NotEqual(reason.ToString(), reason.GetDisplayName());
        }
        Assert.Equal("Spam lub reklama", ReportReason.Spam.GetDisplayName());
    }
}
