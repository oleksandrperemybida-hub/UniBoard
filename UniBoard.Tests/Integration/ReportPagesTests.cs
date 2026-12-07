using System.Net;
using Microsoft.EntityFrameworkCore;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using static UniBoard.Tests.Integration.FlowHelpers;

namespace UniBoard.Tests.Integration;

/// <summary>
/// Task 23: zgłaszanie ogłoszeń (HTTP) - przycisk "Zgłoś", formularz zgłoszenia
/// i lista zgłoszeń w panelu administratora (/Admin/Reports).
/// </summary>
public class ReportPagesTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public ReportPagesTests(UniBoardFactory factory) => _factory = factory;

    private async Task<ApplicationUser> SeedUserAsync()
    {
        var user = TestData.MakeUser(email: UniqueEmail());
        await _factory.SeedAsync(async db =>
        {
            db.Users.Add(user);
            await db.SaveChangesAsync();
        });
        return user;
    }

    private Task<List<Report>> ReportsOfAsync(int announcementId)
        => _factory.QueryAsync(db => db.Reports.AsNoTracking().Where(r => r.AnnouncementId == announcementId).ToListAsync());

    private static Dictionary<string, string> ReportForm(ReportReason reason, string comment = "") => new()
    {
        ["Input.Reason"] = ((int)reason).ToString(),
        ["Input.Comment"] = comment
    };

    // ---------- przycisk "Zgłoś" na stronie szczegółów ----------

    [Fact]
    public async Task Details_OtherUser_SeesReportLink()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var user = await SeedUserAsync();

        var html = await _factory.CreateClientFor(user.Id, "User").GetStringAsync($"/Announcements/Details/{seeded.Announcement.Id}");

        Assert.Contains($"href=\"/Announcements/Report/{seeded.Announcement.Id}\"", html);
    }

    [Fact]
    public async Task Details_Author_DoesNotSeeReportLink()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var html = await _factory.CreateClientFor(seeded.User.Id, "User").GetStringAsync($"/Announcements/Details/{seeded.Announcement.Id}");

        Assert.DoesNotContain($"/Announcements/Report/{seeded.Announcement.Id}", html);
    }

    // ---------- formularz zgłoszenia ----------

    [Fact]
    public async Task Report_Anonymous_IsRedirectedToLogin()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await _factory.CreateClientNoRedirect().GetAsync($"/Announcements/Report/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Report_Author_IsDenied()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await _factory.CreateClientFor(seeded.User.Id, "User").GetAsync($"/Announcements/Report/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Report_MissingAnnouncement_Returns404()
    {
        var user = await SeedUserAsync();

        var response = await _factory.CreateClientFor(user.Id, "User").GetAsync("/Announcements/Report/987654");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Report_OtherUser_SeesFormWithReasons()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Tytul do zgloszenia");
        var user = await SeedUserAsync();

        var html = WebUtility.HtmlDecode(await _factory.CreateClientFor(user.Id, "User").GetStringAsync($"/Announcements/Report/{seeded.Announcement.Id}"));

        Assert.Contains("Tytul do zgloszenia", html);
        Assert.Contains("Spam lub reklama", html);
        Assert.Contains("Wyślij zgłoszenie", html);
    }

    [Fact]
    public async Task Report_Post_SavesReport_AndShowsThanksOnDetails()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var user = await SeedUserAsync();
        var client = _factory.CreateClientFor(user.Id, "User");

        var response = await PostFormAsync(client, $"/Announcements/Report/{seeded.Announcement.Id}",
            ReportForm(ReportReason.Fraud, "Prosi o przedplate"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains($"/Announcements/Details/{seeded.Announcement.Id}", response.Headers.Location!.ToString());
        var report = Assert.Single(await ReportsOfAsync(seeded.Announcement.Id));
        Assert.Equal(user.Id, report.ReporterId);
        Assert.Equal(ReportReason.Fraud, report.Reason);
        Assert.Equal("Prosi o przedplate", report.Comment);

        var details = await client.GetStringAsync(response.Headers.Location!.ToString());
        Assert.Contains("Zgłoszenie zostało przekazane administratorowi", WebUtility.HtmlDecode(details));   // Razor koduje polskie znaki w @wyrażeniach

        var again = await client.GetStringAsync($"/Announcements/Report/{seeded.Announcement.Id}");
        Assert.Contains("zostało już przez Ciebie zgłoszone", again);
    }

    [Fact]
    public async Task Report_PostWithoutReason_ShowsError_AndSavesNothing()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var user = await SeedUserAsync();

        var response = await PostFormAsync(_factory.CreateClientFor(user.Id, "User"),
            $"/Announcements/Report/{seeded.Announcement.Id}", new() { ["Input.Reason"] = "" });
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Wybierz powód zgłoszenia", WebUtility.HtmlDecode(html));
        Assert.Empty(await ReportsOfAsync(seeded.Announcement.Id));
    }

    // ---------- panel administratora ----------

    [Fact]
    public async Task AdminReports_Anonymous_IsRedirectedToLogin()
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync("/Admin/Reports");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task AdminReports_RegularUser_IsDenied()
    {
        var response = await _factory.CreateClientFor("jakis-user", "User").GetAsync("/Admin/Reports");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task AdminReports_Administrator_SeesReport_AndCanDeleteAnnouncement()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Super oferta kliknij");
        var user = await SeedUserAsync();
        await PostFormAsync(_factory.CreateClientFor(user.Id, "User"),
            $"/Announcements/Report/{seeded.Announcement.Id}", ReportForm(ReportReason.Spam, "Link do phishingu"));
        var admin = _factory.CreateClientFor("admin-id", "Administrator");

        var html = WebUtility.HtmlDecode(await admin.GetStringAsync("/Admin/Reports"));
        Assert.Contains("Super oferta kliknij", html);
        Assert.Contains("Spam lub reklama", html);
        Assert.Contains("Link do phishingu", html);
        Assert.Contains(user.Email!, html);

        var adminIndex = WebUtility.HtmlDecode(await admin.GetStringAsync("/Admin"));
        Assert.Contains("Zgłoszone (1)", adminIndex);

        var reportId = (await ReportsOfAsync(seeded.Announcement.Id)).Single().Id;
        var response = await PostFormAsync(admin, $"/Admin/Reports?handler=DeleteAnnouncement&id={reportId}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await _factory.QueryAsync(db => db.Announcements.AnyAsync(a => a.Id == seeded.Announcement.Id)));
        Assert.Empty(await ReportsOfAsync(seeded.Announcement.Id));
    }

    [Fact]
    public async Task AdminReports_Dismiss_HidesReportFromNewList()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Niewinne ogloszenie");
        var user = await SeedUserAsync();
        await PostFormAsync(_factory.CreateClientFor(user.Id, "User"),
            $"/Announcements/Report/{seeded.Announcement.Id}", ReportForm(ReportReason.Other));
        var admin = _factory.CreateClientFor("admin-id", "Administrator");
        var reportId = (await ReportsOfAsync(seeded.Announcement.Id)).Single().Id;

        var response = await PostFormAsync(admin, $"/Admin/Reports?handler=Dismiss&id={reportId}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True((await ReportsOfAsync(seeded.Announcement.Id)).Single().IsResolved);
        Assert.DoesNotContain("Niewinne ogloszenie", await admin.GetStringAsync("/Admin/Reports"));
        Assert.Contains("Niewinne ogloszenie", await admin.GetStringAsync("/Admin/Reports?showAll=true"));
    }

    [Fact]
    public async Task AdminTabs_ContainReportsTab()
    {
        var html = await _factory.CreateClientFor("admin-id", "Administrator").GetStringAsync("/Admin/Categories");

        Assert.Contains("href=\"/Admin/Reports\"", html);
    }
}
