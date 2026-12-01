using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UniBoard.Tests.Helpers;

namespace UniBoard.Tests.Integration;

/// <summary>Task 16: zarządzanie kategoriami przez administratora (testy integracyjne HTTP).</summary>
public class AdminCategoriesPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public AdminCategoriesPageTests(UniBoardFactory factory) => _factory = factory;

    private static string ExtractAntiforgeryToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Nie znaleziono tokenu antiforgery na stronie.");
        return match.Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostHandlerAsync(
        HttpClient client, string handlerUrl, Dictionary<string, string> fields)
    {
        var getResponse = await client.GetAsync("/Admin/Categories");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var html = await getResponse.Content.ReadAsStringAsync();
        var token = ExtractAntiforgeryToken(html);

        var payload = new Dictionary<string, string>(fields)
        {
            ["__RequestVerificationToken"] = token
        };

        var request = new HttpRequestMessage(HttpMethod.Post, handlerUrl)
        {
            Content = new FormUrlEncodedContent(payload)
        };

        if (getResponse.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            var cookieHeader = string.Join("; ", cookies.Select(c => c.Split(';')[0]));
            request.Headers.Add("Cookie", cookieHeader);
        }

        return await client.SendAsync(request);
    }

    // ---------- kontrola dostępu ----------

    [Fact]
    public async Task Categories_Anonymous_IsRedirectedToLogin()
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync("/Admin/Categories");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Categories_RegularUser_IsDenied()
    {
        var response = await _factory.CreateClientFor("user-id", "User").GetAsync("/Admin/Categories");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Error", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Categories_Administrator_HasAccess_AndAdminIndexLinksToIt()
    {
        var client = _factory.CreateClientFor("admin-id", "Administrator");

        var adminIndexHtml = await client.GetStringAsync("/Admin");
        Assert.Contains("/Admin/Categories", adminIndexHtml);

        var response = await client.GetAsync("/Admin/Categories");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Zarządzanie kategoriami", html);
    }

    // ---------- operacje CRUD ----------

    [Fact]
    public async Task CreateEditDelete_EndToEnd_WorksForAdministrator()
    {
        var client = _factory.CreateClientFor("admin-id", "Administrator");
        var uniqueName = $"Kat-{Guid.NewGuid():N}"[..16];
        var renamedName = $"Nowa-{Guid.NewGuid():N}"[..16];

        // 1. Dodanie kategorii
        var createResponse = await PostHandlerAsync(
            client,
            "/Admin/Categories?handler=Create",
            new Dictionary<string, string> { ["Input.Name"] = uniqueName });

        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

        var created = await _factory.QueryAsync(db =>
            db.Categories.SingleOrDefaultAsync(c => c.Name == uniqueName));
        Assert.NotNull(created);

        // 2. Edycja nazwy kategorii
        var editResponse = await PostHandlerAsync(
            client,
            "/Admin/Categories?handler=Edit",
            new Dictionary<string, string>
            {
                ["id"] = created!.Id.ToString(),
                ["editName"] = renamedName
            });

        Assert.Equal(HttpStatusCode.Redirect, editResponse.StatusCode);

        var updated = await _factory.QueryAsync(db =>
            db.Categories.SingleOrDefaultAsync(c => c.Id == created.Id));
        Assert.NotNull(updated);
        Assert.Equal(renamedName, updated!.Name);

        // 3. Usunięcie pustej kategorii
        var deleteResponse = await PostHandlerAsync(
            client,
            $"/Admin/Categories?handler=Delete&id={created.Id}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);

        var deleted = await _factory.QueryAsync(db =>
            db.Categories.SingleOrDefaultAsync(c => c.Id == created.Id));
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_CategoryWithAnnouncements_IsBlocked_EvenViaDirectPost()
    {
        var categoryId = 0;
        var catName = $"Zajeta-{Guid.NewGuid():N}"[..16];

        await _factory.SeedAsync(async db =>
        {
            var user = TestData.MakeUser(email: $"u-{Guid.NewGuid():N}@test.pl");
            var cat = TestData.MakeCategory(catName);
            db.Users.Add(user);
            db.Categories.Add(cat);
            await db.SaveChangesAsync();

            db.Announcements.Add(TestData.MakeAnnouncement(user.Id, cat.Id, "Powiązane ogłoszenie"));
            await db.SaveChangesAsync();
            categoryId = cat.Id;
        });

        var client = _factory.CreateClientFor("admin-id", "Administrator");

        var response = await PostHandlerAsync(
            client,
            $"/Admin/Categories?handler=Delete&id={categoryId}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var stillExists = await _factory.QueryAsync(db =>
            db.Categories.AnyAsync(c => c.Id == categoryId));
        Assert.True(stillExists);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_IsRejected()
    {
        var client = _factory.CreateClientFor("admin-id", "Administrator");

        var response = await client.PostAsync(
            "/Admin/Categories?handler=Create",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Input.Name"] = "BezTokenu" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
