using System.Net;
using Microsoft.EntityFrameworkCore;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using static UniBoard.Tests.Integration.FlowHelpers;

namespace UniBoard.Tests.Integration;

/// <summary>
/// Task 11: edycja własnego ogłoszenia (HTTP).
/// Obcy użytkownik dostaje przekierowanie na /Error (AccessDeniedPath), anonim - na logowanie.
/// </summary>
public class EditAnnouncementPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public EditAnnouncementPageTests(UniBoardFactory factory) => _factory = factory;

    private Task<Announcement> LoadAsync(int id)
        => _factory.QueryAsync(db => db.Announcements.AsNoTracking().SingleAsync(a => a.Id == id));

    // ---------- dostęp ----------

    [Fact]
    public async Task Edit_Anonymous_IsRedirectedToLogin()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await _factory.CreateClientNoRedirect().GetAsync($"/Announcements/Edit/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Edit_Author_ReceivesFormFilledWithCurrentData()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Tytul edycji", price: 250m);

        var response = await _factory.CreateClientFor(seeded.User.Id, "User")
            .GetAsync($"/Announcements/Edit/{seeded.Announcement.Id}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("value=\"Tytul edycji\"", html);
        Assert.Matches("value=\"250(\\.00)?\"", html);   // 250 albo 250.00
        Assert.Contains("value=\"kontakt@test.pl\"", html);
        Assert.Contains(seeded.Category.Name, html);
        Assert.True(IsOptionSelected(html, seeded.Category.Id));
    }

    [Fact]
    public async Task Edit_AnotherUser_IsDenied()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await _factory.CreateClientFor("ktos-inny", "User")
            .GetAsync($"/Announcements/Edit/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/Announcements/Edit/999999")]
    [InlineData("/Announcements/Edit/abc")]
    public async Task Edit_UnknownOrInvalidId_Returns404(string url)
    {
        var response = await _factory.CreateClientFor("jakis-user", "User").GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- zapis ----------

    [Fact]
    public async Task Edit_Author_SavesChanges_RedirectsToDetails_AndShowsMessage()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var client = _factory.CreateClientFor(seeded.User.Id, "User");
        var newTitle = $"Nowy {Guid.NewGuid():N}"[..12];

        var response = await PostFormAsync(
            client, $"/Announcements/Edit/{seeded.Announcement.Id}", AnnouncementForm(newTitle, seeded.Category.Id));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith($"/Announcements/Details/{seeded.Announcement.Id}", response.Headers.Location!.ToString());

        var saved = await LoadAsync(seeded.Announcement.Id);
        Assert.Equal(newTitle, saved.Title);
        Assert.Equal("nowy@test.pl", saved.Contact);
        Assert.Equal(300m, saved.Price);
        Assert.Equal(seeded.User.Id, saved.AuthorId);
        Assert.Equal(seeded.Announcement.CreatedAt, saved.CreatedAt);

        var details = await client.GetStringAsync($"/Announcements/Details/{seeded.Announcement.Id}");
        Assert.Contains(newTitle, details);
        Assert.Contains("alert-success", details);
    }

    [Fact]
    public async Task Edit_PostByAnotherUser_IsDenied_AndChangesNothing()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Nie ruszac");
        var client = _factory.CreateClientFor("ktos-inny", "User");

        var response = await PostFormAsync(
            client, $"/Announcements/Edit/{seeded.Announcement.Id}", AnnouncementForm("Zmienione", seeded.Category.Id));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
        Assert.Equal("Nie ruszac", (await LoadAsync(seeded.Announcement.Id)).Title);
    }

    [Fact]
    public async Task Edit_PostWithEmptyTitle_ShowsValidationError_AndChangesNothing()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Bez zmian");
        var client = _factory.CreateClientFor(seeded.User.Id, "User");

        var response = await PostFormAsync(
            client, $"/Announcements/Edit/{seeded.Announcement.Id}", AnnouncementForm("", seeded.Category.Id));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("field-validation-error", html);
        Assert.Equal("Bez zmian", (await LoadAsync(seeded.Announcement.Id)).Title);
    }

    [Fact]
    public async Task Edit_Overposting_AuthorAndDateFromForm_AreIgnored()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var client = _factory.CreateClientFor(seeded.User.Id, "User");
        var form = AnnouncementForm("Proba overpostingu", seeded.Category.Id);
        form["Input.AuthorId"] = "ktos-inny";
        form["AuthorId"] = "ktos-inny";
        form["Input.CreatedAt"] = "2000-01-01T00:00:00";
        form["CreatedAt"] = "2000-01-01T00:00:00";

        var response = await PostFormAsync(client, $"/Announcements/Edit/{seeded.Announcement.Id}", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var saved = await LoadAsync(seeded.Announcement.Id);
        Assert.Equal(seeded.User.Id, saved.AuthorId);
        Assert.Equal(seeded.Announcement.CreatedAt, saved.CreatedAt);
    }

    [Fact]
    public async Task Edit_PostWithoutAntiforgeryToken_IsRejected()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var client = _factory.CreateClientFor(seeded.User.Id, "User");

        var response = await client.PostAsync(
            $"/Announcements/Edit/{seeded.Announcement.Id}",
            new FormUrlEncodedContent(AnnouncementForm("Bez tokenu", seeded.Category.Id)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- przycisk "Edytuj" na stronie szczegółów ----------

    [Fact]
    public async Task Details_EditButton_IsVisibleOnlyForAuthor()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var editUrl = $"/Announcements/Edit/{seeded.Announcement.Id}";
        var detailsUrl = $"/Announcements/Details/{seeded.Announcement.Id}";

        var authorHtml = await _factory.CreateClientFor(seeded.User.Id, "User").GetStringAsync(detailsUrl);
        var otherHtml = await _factory.CreateClientFor("ktos-inny", "User").GetStringAsync(detailsUrl);
        var anonymousHtml = await _factory.CreateClientNoRedirect().GetStringAsync(detailsUrl);

        Assert.Contains(editUrl, authorHtml);
        Assert.DoesNotContain(editUrl, otherHtml);
        Assert.DoesNotContain(editUrl, anonymousHtml);
    }
}

/// <summary>Task 12: usuwanie własnego ogłoszenia (HTTP).</summary>
public class DeleteAnnouncementPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public DeleteAnnouncementPageTests(UniBoardFactory factory) => _factory = factory;

    private Task<bool> ExistsAsync(int id)
        => _factory.QueryAsync(db => db.Announcements.AnyAsync(a => a.Id == id));

    // ---------- strona potwierdzenia (GET) ----------

    [Fact]
    public async Task Delete_Anonymous_IsRedirectedToLogin()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await _factory.CreateClientNoRedirect().GetAsync($"/Announcements/Delete/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Delete_Author_SeesConfirmationPage_AndNothingIsDeletedByGet()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Do potwierdzenia");

        var response = await _factory.CreateClientFor(seeded.User.Id, "User")
            .GetAsync($"/Announcements/Delete/{seeded.Announcement.Id}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Usunąć ogłoszenie?", html);
        Assert.Contains("Do potwierdzenia", html);
        Assert.True(await ExistsAsync(seeded.Announcement.Id));
    }

    [Fact]
    public async Task Delete_GetByAnotherUser_IsDenied()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await _factory.CreateClientFor("ktos-inny", "User")
            .GetAsync($"/Announcements/Delete/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("/Announcements/Delete/999999")]
    [InlineData("/Announcements/Delete/abc")]
    public async Task Delete_UnknownOrInvalidId_Returns404(string url)
    {
        var response = await _factory.CreateClientFor("jakis-user", "User").GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- usunięcie (POST) ----------

    [Fact]
    public async Task Delete_PostByAuthor_RemovesAnnouncement_RedirectsToList_AndShowsMessage()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Znikne za chwile");
        var client = _factory.CreateClientFor(seeded.User.Id, "User");

        var response = await PostFormAsync(client, $"/Announcements/Delete/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
        Assert.False(await ExistsAsync(seeded.Announcement.Id));

        var list = await client.GetStringAsync("/");
        Assert.Contains("alert-success", list);
        Assert.DoesNotContain("Znikne za chwile", list);

        var details = await client.GetAsync($"/Announcements/Details/{seeded.Announcement.Id}");
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
    }

    [Fact]
    public async Task Delete_PostByAuthor_KeepsOtherAnnouncements()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Pierwsze");
        var other = await SeedAnnouncementForAsync(_factory, seeded.User.Id, seeded.Category.Id, "Drugie");

        await PostFormAsync(_factory.CreateClientFor(seeded.User.Id, "User"), $"/Announcements/Delete/{seeded.Announcement.Id}");

        Assert.False(await ExistsAsync(seeded.Announcement.Id));
        Assert.True(await ExistsAsync(other.Id));
    }

    [Fact]
    public async Task Delete_PostByAnotherUser_IsDenied_AndNothingIsDeleted()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await PostFormAsync(
            _factory.CreateClientFor("ktos-inny", "User"), $"/Announcements/Delete/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
        Assert.True(await ExistsAsync(seeded.Announcement.Id));
    }

    [Fact]
    public async Task Delete_PostByAdministrator_ThroughAuthorPage_IsDenied()
    {
        // Administrator usuwa cudze ogłoszenia w panelu /Admin, a nie przez stronę autora.
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await PostFormAsync(
            _factory.CreateClientFor("admin-id", "Administrator"), $"/Announcements/Delete/{seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await ExistsAsync(seeded.Announcement.Id));
    }

    [Fact]
    public async Task Delete_PostForUnknownId_Returns404()
    {
        var response = await PostFormAsync(_factory.CreateClientFor("jakis-user", "User"), "/Announcements/Delete/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_PostWithoutAntiforgeryToken_IsRejected_AndNothingIsDeleted()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var client = _factory.CreateClientFor(seeded.User.Id, "User");

        var response = await client.PostAsync(
            $"/Announcements/Delete/{seeded.Announcement.Id}", new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await ExistsAsync(seeded.Announcement.Id));
    }

    // ---------- okno potwierdzenia na stronie szczegółów ----------

    [Fact]
    public async Task Details_DeleteModal_IsVisibleOnlyForAuthor()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var detailsUrl = $"/Announcements/Details/{seeded.Announcement.Id}";

        var authorHtml = await _factory.CreateClientFor(seeded.User.Id, "User").GetStringAsync(detailsUrl);
        var otherHtml = await _factory.CreateClientFor("ktos-inny", "User").GetStringAsync(detailsUrl);
        var anonymousHtml = await _factory.CreateClientNoRedirect().GetStringAsync(detailsUrl);

        Assert.Contains("id=\"deleteModal\"", authorHtml);
        Assert.DoesNotContain("deleteModal", otherHtml);
        Assert.DoesNotContain("deleteModal", anonymousHtml);
    }
}
