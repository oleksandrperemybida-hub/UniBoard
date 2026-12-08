using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniBoard.Data;
using UniBoard.Models;
using UniBoard.Pages.Admin;
using UniBoard.Tests.Helpers;
using AdminIndexModel = UniBoard.Pages.Admin.IndexModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 23: lista zgłoszeń w panelu administratora (logika Admin/ReportsModel).</summary>
public class AdminReportsModelTests
{
    private static async Task<(Announcement Announcement, ApplicationUser Reporter)> SeedAnnouncementAsync(
        ApplicationDbContext ctx, string title = "Zgloszone")
    {
        var author = TestData.MakeUser();
        var reporter = TestData.MakeUser();
        var category = TestData.MakeCategory(TestDataName());
        ctx.Users.AddRange(author, reporter);
        ctx.Categories.Add(category);
        await ctx.SaveChangesAsync();

        var announcement = TestData.MakeAnnouncement(author.Id, category.Id, title);
        ctx.Announcements.Add(announcement);
        await ctx.SaveChangesAsync();
        return (announcement, reporter);
    }

    private static string TestDataName() => $"Kat-{Guid.NewGuid():N}"[..20];

    private static Report MakeReport(int announcementId, string reporterId, bool resolved = false, DateTime? at = null)
        => new()
        {
            AnnouncementId = announcementId,
            ReporterId = reporterId,
            Reason = ReportReason.Spam,
            IsResolved = resolved,
            CreatedAt = at ?? DateTime.UtcNow
        };

    [Fact]
    public void ReportsPage_RequiresAdministratorRole()
    {
        var attribute = Assert.Single(typeof(ReportsModel).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>());
        Assert.Equal(AppRoles.Administrator, attribute.Roles);
    }

    [Fact]
    public async Task OnGet_ByDefault_ShowsOnlyNewReports_NewestFirst()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (a1, r1) = await SeedAnnouncementAsync(ctx, "Pierwsze");
        var (a2, r2) = await SeedAnnouncementAsync(ctx, "Drugie");
        var (a3, r3) = await SeedAnnouncementAsync(ctx, "Rozpatrzone");
        ctx.Reports.AddRange(
            MakeReport(a1.Id, r1.Id, at: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)),
            MakeReport(a2.Id, r2.Id, at: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc)),
            MakeReport(a3.Id, r3.Id, resolved: true));
        await ctx.SaveChangesAsync();

        var model = new ReportsModel(ctx).Attach();
        await model.OnGetAsync();

        Assert.Equal(2, model.Reports.Count);
        Assert.Equal("Drugie", model.Reports[0].Announcement!.Title);
        Assert.All(model.Reports, r =>
        {
            Assert.False(r.IsResolved);
            Assert.NotNull(r.Reporter);
            Assert.NotNull(r.Announcement!.Category);
        });
        Assert.Equal(2, model.OpenCount);
    }

    [Fact]
    public async Task OnGet_ShowAll_IncludesResolved_NewOnTop()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (a1, r1) = await SeedAnnouncementAsync(ctx, "Nowe");
        var (a2, r2) = await SeedAnnouncementAsync(ctx, "Stare rozpatrzone");
        ctx.Reports.AddRange(
            MakeReport(a1.Id, r1.Id, at: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            MakeReport(a2.Id, r2.Id, resolved: true, at: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)));
        await ctx.SaveChangesAsync();

        var model = new ReportsModel(ctx) { ShowAll = true }.Attach();
        await model.OnGetAsync();

        Assert.Equal(2, model.Reports.Count);
        Assert.False(model.Reports[0].IsResolved);   // nowe zawsze przed rozpatrzonymi
        Assert.Equal(1, model.OpenCount);
    }

    [Fact]
    public async Task OnPostDismiss_MarksReportResolved_AndKeepsAnnouncement()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (announcement, reporter) = await SeedAnnouncementAsync(ctx);
        var report = MakeReport(announcement.Id, reporter.Id);
        ctx.Reports.Add(report);
        await ctx.SaveChangesAsync();

        var model = new ReportsModel(ctx).Attach();
        var result = await model.OnPostDismissAsync(report.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.False(string.IsNullOrWhiteSpace(model.StatusMessage));
        await using var fresh = db.CreateContext();
        Assert.True((await fresh.Reports.SingleAsync()).IsResolved);
        Assert.Equal(1, await fresh.Announcements.CountAsync());
    }

    [Fact]
    public async Task OnPostDismiss_MissingReport_ReturnsNotFound()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var result = await new ReportsModel(ctx).Attach().OnPostDismissAsync(12345);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnPostDeleteAnnouncement_RemovesAnnouncement_AndAllItsReports()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (announcement, reporter) = await SeedAnnouncementAsync(ctx, "Spam");
        var (other, otherReporter) = await SeedAnnouncementAsync(ctx, "Inne zgloszone");
        var secondReporter = TestData.MakeUser();
        ctx.Users.Add(secondReporter);
        await ctx.SaveChangesAsync();
        var report = MakeReport(announcement.Id, reporter.Id);
        ctx.Reports.AddRange(report, MakeReport(announcement.Id, secondReporter.Id), MakeReport(other.Id, otherReporter.Id));
        await ctx.SaveChangesAsync();

        var model = new ReportsModel(ctx).Attach();
        var result = await model.OnPostDeleteAnnouncementAsync(report.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Contains("Spam", model.StatusMessage);
        await using var fresh = db.CreateContext();
        Assert.False(await fresh.Announcements.AnyAsync(a => a.Id == announcement.Id));
        var left = Assert.Single(await fresh.Reports.ToListAsync());   // zostało tylko zgłoszenie innego ogłoszenia
        Assert.Equal(other.Id, left.AnnouncementId);
    }

    [Fact]
    public async Task OnPostDeleteAnnouncement_MissingReport_ReturnsNotFound()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();

        var result = await new ReportsModel(ctx).Attach().OnPostDeleteAnnouncementAsync(999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task AdminIndex_CountsOnlyNewReportsPerAnnouncement()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (reported, r1) = await SeedAnnouncementAsync(ctx, "Zgloszone");
        var (clean, r2) = await SeedAnnouncementAsync(ctx, "Czyste");
        var r3 = TestData.MakeUser();
        ctx.Users.Add(r3);
        await ctx.SaveChangesAsync();
        ctx.Reports.AddRange(
            MakeReport(reported.Id, r1.Id),
            MakeReport(reported.Id, r3.Id),
            MakeReport(clean.Id, r2.Id, resolved: true));
        await ctx.SaveChangesAsync();

        var model = new AdminIndexModel(ctx);
        await model.OnGetAsync();

        Assert.Equal(2, model.OpenReportCounts[reported.Id]);
        Assert.False(model.OpenReportCounts.ContainsKey(clean.Id));   // rozpatrzone się nie liczą
    }

    [Fact]
    public async Task Database_RejectsDuplicateReportOfSameUser()
    {
        using var db = new TestDb();
        await using var ctx = db.CreateContext();
        var (announcement, reporter) = await SeedAnnouncementAsync(ctx);
        ctx.Reports.Add(MakeReport(announcement.Id, reporter.Id));
        await ctx.SaveChangesAsync();

        ctx.Reports.Add(MakeReport(announcement.Id, reporter.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync());
    }
}
