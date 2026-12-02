using System.Text.RegularExpressions;
using UniBoard.Models;
using UniBoard.Tests.Helpers;

namespace UniBoard.Tests.Integration;

/// <summary>Wspólne pomocniki testów integracyjnych Sprintu 2 (dane testowe + wysyłanie formularzy).</summary>
public static class FlowHelpers
{
    public sealed record Seeded(ApplicationUser User, Category Category, Announcement Announcement);

    public static string UniqueEmail() => $"u-{Guid.NewGuid():N}@test.pl";

    public static string UniqueName(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..24];

    /// <summary>Tworzy nowego autora, nową (unikalną) kategorię i jedno ogłoszenie.</summary>
    public static async Task<Seeded> SeedAnnouncementAsync(
        UniBoardFactory factory, string? title = null, decimal? price = 250m)
    {
        var user = TestData.MakeUser(email: UniqueEmail());
        var category = TestData.MakeCategory(UniqueName("Kat"));
        var announcement = TestData.MakeAnnouncement(
            user.Id, 0, title ?? $"Tytul {Guid.NewGuid():N}"[..14], price: price, contact: "kontakt@test.pl");

        await factory.SeedAsync(async db =>
        {
            db.Users.Add(user);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            announcement.CategoryId = category.Id;
            db.Announcements.Add(announcement);
            await db.SaveChangesAsync();
        });

        return new Seeded(user, category, announcement);
    }

    /// <summary>Dodaje ogłoszenie danego autora w danej kategorii.</summary>
    public static async Task<Announcement> SeedAnnouncementForAsync(
        UniBoardFactory factory, string authorId, int categoryId, string title)
    {
        var announcement = TestData.MakeAnnouncement(authorId, categoryId, title);
        await factory.SeedAsync(async db =>
        {
            db.Announcements.Add(announcement);
            await db.SaveChangesAsync();
        });
        return announcement;
    }

    /// <summary>
    /// Wysyła formularz POST z tokenem antiforgery. Token jest związany z zalogowanym użytkownikiem
    /// i ciasteczkiem klienta, nie z konkretną stroną - bierzemy go ze strony /Announcements/Create.
    /// </summary>
    public static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string url, Dictionary<string, string>? fields = null)
    {
        var token = await UniBoardFactory.GetAntiforgeryTokenAsync(client, "/Announcements/Create");
        var payload = new Dictionary<string, string>(fields ?? new Dictionary<string, string>())
        {
            ["__RequestVerificationToken"] = token
        };
        return await client.PostAsync(url, new FormUrlEncodedContent(payload));
    }

    public static Dictionary<string, string> AnnouncementForm(string title, int categoryId) => new()
    {
        ["Input.Title"] = title,
        ["Input.Description"] = "Nowy opis ogloszenia",
        ["Input.Price"] = "300",
        ["Input.Contact"] = "nowy@test.pl",
        ["Input.CategoryId"] = categoryId.ToString()
    };

    public static int CountCards(string html) => Regex.Matches(html, "class=\"card h-100").Count;

    /// <summary>Czy w HTML opcja listy o danym value ma atrybut selected (kolejność atrybutów nie ma znaczenia).</summary>
    public static bool IsOptionSelected(string html, int value)
        => Regex.IsMatch(html, $"<option[^>]*value=\"{value}\"[^>]*selected")
           || Regex.IsMatch(html, $"<option[^>]*selected[^>]*value=\"{value}\"");
}
