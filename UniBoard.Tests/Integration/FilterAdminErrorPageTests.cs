using System.Net;
using Microsoft.EntityFrameworkCore;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using static UniBoard.Tests.Integration.FlowHelpers;

namespace UniBoard.Tests.Integration;

/// <summary>Task 14: filtrowanie ogłoszeń po kategorii na stronie głównej (HTTP, prawdziwy HTML).</summary>
public class CategoryFilterPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public CategoryFilterPageTests(UniBoardFactory factory) => _factory = factory;

    private async Task<(ApplicationUser User, Category Category)> SeedCategoryWithAsync(
        string prefix, int count, DateTime? firstDate = null)
    {
        var user = TestData.MakeUser(email: UniqueEmail());
        var category = TestData.MakeCategory(UniqueName("Kat"));
        await _factory.SeedAsync(async db =>
        {
            db.Users.Add(user);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            var start = firstDate ?? new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            for (var i = 1; i <= count; i++)
            {
                db.Announcements.Add(TestData.MakeAnnouncement(
                    user.Id, category.Id, $"{prefix}{i:D2}", createdAt: start.AddMinutes(i)));
            }
            await db.SaveChangesAsync();
        });
        return (user, category);
    }

    [Fact]
    public async Task Filter_ShowsOnlyAnnouncementsOfChosenCategory()
    {
        var (_, catA) = await SeedCategoryWithAsync("AAA", 3);
        await SeedCategoryWithAsync("BBB", 2);

        var html = await _factory.CreateClientNoRedirect().GetStringAsync($"/?CategoryId={catA.Id}");

        Assert.Equal(3, CountCards(html));
        Assert.Contains("AAA01", html);
        Assert.DoesNotContain("BBB01", html);
        Assert.Contains("Liczba ogłoszeń: 3", html);
    }

    [Fact]
    public async Task Filter_DropdownListsCategories_AndMarksChosenOne()
    {
        var (_, catA) = await SeedCategoryWithAsync("CCC", 1);
        var (_, catB) = await SeedCategoryWithAsync("DDD", 1);

        var html = await _factory.CreateClientNoRedirect().GetStringAsync($"/?CategoryId={catA.Id}");

        Assert.Contains("Wszystkie kategorie", html);
        Assert.Contains(catA.Name, html);
        Assert.Contains(catB.Name, html);
        Assert.True(IsOptionSelected(html, catA.Id));
        Assert.False(IsOptionSelected(html, catB.Id));
    }

    [Fact]
    public async Task Filter_ClearFilterLink_IsVisibleOnlyWhenFilterIsActive()
    {
        var (_, cat) = await SeedCategoryWithAsync("EEE", 1);
        var client = _factory.CreateClientNoRedirect();

        var filtered = await client.GetStringAsync($"/?CategoryId={cat.Id}");
        var all = await client.GetStringAsync("/");

        Assert.Contains("Wyczyść filtr", filtered);
        Assert.DoesNotContain("Wyczyść filtr", all);
    }

    [Fact]
    public async Task Filter_Pagination_KeepsChosenCategoryInLinks()
    {
        var (_, cat) = await SeedCategoryWithAsync("FFF", 10);
        var client = _factory.CreateClientNoRedirect();

        var page1 = await client.GetStringAsync($"/?CategoryId={cat.Id}");
        var page2 = await client.GetStringAsync($"/?CategoryId={cat.Id}&strona=2");

        Assert.Equal(9, CountCards(page1));
        Assert.Contains($"CategoryId={cat.Id}", page1.Split("pagination")[1]);   // linki stronicowania zachowują filtr
        Assert.Equal(1, CountCards(page2));
        Assert.Contains("FFF01", page2);                                          // najstarsze na drugiej stronie
        Assert.Contains("Liczba ogłoszeń: 10", page2);
    }

    [Fact]
    public async Task Filter_EmptyCategory_ShowsEmptyStateWithLinkToAll()
    {
        var category = TestData.MakeCategory(UniqueName("Pusta"));
        await _factory.SeedAsync(async db =>
        {
            db.Categories.Add(category);
            await db.SaveChangesAsync();
        });

        var html = await _factory.CreateClientNoRedirect().GetStringAsync($"/?CategoryId={category.Id}");

        Assert.Equal(0, CountCards(html));
        Assert.Contains("Brak ogłoszeń w wybranej kategorii.", html);
        Assert.Contains("Pokaż wszystkie ogłoszenia", html);
    }

    [Theory]
    [InlineData("/?CategoryId=999999")]
    [InlineData("/?CategoryId=-1")]
    [InlineData("/?CategoryId=abc")]
    [InlineData("/?CategoryId=")]
    [InlineData("/?CategoryId=1&strona=abc")]
    public async Task Filter_InvalidOrUnknownValues_NeverBreakThePage(string url)
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Filter_WithoutCategory_ShowsAnnouncementsFromAllCategories()
    {
        // daty w przyszłości - te ogłoszenia są na pierwszej stronie listy niezależnie od danych z innych testów
        var future = new DateTime(2035, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        await SeedCategoryWithAsync("GGG", 1, future);
        await SeedCategoryWithAsync("HHH", 1, future);

        var html = await _factory.CreateClientNoRedirect().GetStringAsync("/?CategoryId=");

        Assert.Contains("GGG01", html);
        Assert.Contains("HHH01", html);
    }
}

/// <summary>Task 15: panel administratora - zarządzanie wszystkimi ogłoszeniami (HTTP).</summary>
public class AdminAnnouncementsPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public AdminAnnouncementsPageTests(UniBoardFactory factory) => _factory = factory;

    private HttpClient AdminClient() => _factory.CreateClientFor("admin-id", "Administrator");

    private Task<bool> ExistsAsync(int id)
        => _factory.QueryAsync(db => db.Announcements.AnyAsync(a => a.Id == id));

    [Fact]
    public async Task AdminPanel_ListsAnnouncementsOfAllAuthors_WithDeleteButtons()
    {
        var first = await SeedAnnouncementAsync(_factory, title: "Panel jeden");
        var second = await SeedAnnouncementAsync(_factory, title: "Panel dwa");

        var response = await AdminClient().GetAsync("/Admin");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Panel jeden", html);
        Assert.Contains("Panel dwa", html);
        Assert.Contains(first.User.Email!, html);                     // kolumna "Autor"
        Assert.Contains(second.User.Email!, html);
        Assert.Matches("action=\"/Admin\\?[^\"]*handler=Delete", html);   // formularz usuwania przy każdym wierszu
        Assert.Contains("/Admin/Categories", html);                   // zakładka "Kategorie"
    }

    [Fact]
    public async Task AdminDelete_RemovesAnotherUsersAnnouncement_AndShowsMessage()
    {
        var seeded = await SeedAnnouncementAsync(_factory, title: "Admin usunie");
        var client = AdminClient();

        var response = await PostFormAsync(client, $"/Admin?handler=Delete&id={seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await ExistsAsync(seeded.Announcement.Id));

        var panel = await client.GetStringAsync("/Admin");
        Assert.Contains("alert-success", panel);
        Assert.DoesNotContain("Admin usunie", panel);
    }

    [Fact]
    public async Task AdminDelete_KeepsOtherAnnouncements()
    {
        var removed = await SeedAnnouncementAsync(_factory, title: "Usuniete");
        var kept = await SeedAnnouncementAsync(_factory, title: "Zostaje");

        await PostFormAsync(AdminClient(), $"/Admin?handler=Delete&id={removed.Announcement.Id}");

        Assert.False(await ExistsAsync(removed.Announcement.Id));
        Assert.True(await ExistsAsync(kept.Announcement.Id));
    }

    [Fact]
    public async Task AdminDelete_ByRegularUser_IsDenied_AndNothingIsDeleted()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await PostFormAsync(
            _factory.CreateClientFor(seeded.User.Id, "User"), $"/Admin?handler=Delete&id={seeded.Announcement.Id}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
        Assert.True(await ExistsAsync(seeded.Announcement.Id));
    }

    [Fact]
    public async Task AdminDelete_UnknownId_Returns404()
    {
        var response = await PostFormAsync(AdminClient(), "/Admin?handler=Delete&id=999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AdminDelete_WithoutAntiforgeryToken_IsRejected_AndNothingIsDeleted()
    {
        var seeded = await SeedAnnouncementAsync(_factory);

        var response = await AdminClient().PostAsync(
            $"/Admin?handler=Delete&id={seeded.Announcement.Id}", new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await ExistsAsync(seeded.Announcement.Id));
    }

    [Fact]
    public async Task AdminPanel_Anonymous_IsRedirectedToLogin()
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }
}

/// <summary>Panel administratora na pustej bazie (osobna klasa = osobna, czysta baza).</summary>
public class AdminEmptyBoardTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public AdminEmptyBoardTests(UniBoardFactory factory) => _factory = factory;

    [Fact]
    public async Task AdminPanel_WithoutAnnouncements_ShowsEmptyMessage()
    {
        var html = await _factory.CreateClientFor("admin-id", "Administrator").GetStringAsync("/Admin");

        Assert.Contains("Brak ogłoszeń w bazie danych.", html);
    }
}

/// <summary>Własne strony błędów 403 / 404 (Program.cs: UseStatusCodePagesWithReExecute + AccessDeniedPath).</summary>
public class ErrorPagesTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public ErrorPagesTests(UniBoardFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/to-nie-istnieje")]
    [InlineData("/Announcements/Details/999999")]
    [InlineData("/Announcements/Details/abc")]
    public async Task UnknownAddress_Returns404_WithCustomPage(string url)
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Nie znaleziono strony", html);
        Assert.Contains("Wróć na stronę główną", html);
    }

    [Fact]
    public async Task NotFoundPage_StillUsesSiteLayout()
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync("/Announcements/Details/999999");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("navbar", html);     // menu z _Layout
        Assert.Contains("UniBoard", html);
    }

    [Fact]
    public async Task RegularUser_OnAdminPage_GetsCustom403Page()
    {
        var client = _factory.CreateClientFor("jakis-user", "User");

        var redirect = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);

        var response = await client.GetAsync(redirect.Headers.Location);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Brak dostępu", html);
        Assert.Contains("403", html);
    }

    [Fact]
    public async Task NotAuthor_OnEditPage_GetsCustom403Page()
    {
        var seeded = await SeedAnnouncementAsync(_factory);
        var client = _factory.CreateClientFor("ktos-inny", "User");

        var redirect = await client.GetAsync($"/Announcements/Edit/{seeded.Announcement.Id}");
        var response = await client.GetAsync(redirect.Headers.Location);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Brak dostępu", await response.Content.ReadAsStringAsync());
    }
}
