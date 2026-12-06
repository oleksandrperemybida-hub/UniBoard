using System.Net;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using static UniBoard.Tests.Integration.FlowHelpers;

namespace UniBoard.Tests.Integration;

/// <summary>Task 19: wyszukiwarka i sortowanie ogłoszeń na stronie głównej (HTTP, prawdziwy HTML).</summary>
public class SearchAndSortPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public SearchAndSortPageTests(UniBoardFactory factory) => _factory = factory;

    private async Task<Category> SeedSearchDatasetAsync(string tag)
    {
        var user = TestData.MakeUser(email: UniqueEmail());
        var category = TestData.MakeCategory(UniqueName("SzukajKat"));
        var baseDate = new DateTime(2026, 4, 1, 10, 0, 0, DateTimeKind.Utc);

        await _factory.SeedAsync(async db =>
        {
            db.Users.Add(user);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            db.Announcements.AddRange(
                TestData.MakeAnnouncement(user.Id, category.Id, $"{tag}-Tani", baseDate.AddHours(1), price: 50m),
                TestData.MakeAnnouncement(user.Id, category.Id, $"{tag}-Drogi", baseDate.AddHours(2), price: 500m),
                TestData.MakeAnnouncement(user.Id, category.Id, $"{tag}-Sredni", baseDate.AddHours(3), price: 200m));
            await db.SaveChangesAsync();
        });

        return category;
    }

    [Fact]
    public async Task SearchQuery_FiltersCards_AndPreservesInputValue()
    {
        var tag = $"Q{Guid.NewGuid():N}"[..8];
        await SeedSearchDatasetAsync(tag);

        var html = await _factory.CreateClientNoRedirect().GetStringAsync($"/?SearchQuery={tag}-Drogi");

        Assert.Equal(1, CountCards(html));
        Assert.Contains($"{tag}-Drogi", html);
        Assert.DoesNotContain($"{tag}-Tani", html);
        Assert.Contains($"value=\"{tag}-Drogi\"", html);
        Assert.Contains("Wyczyść filtry", html);
    }

    [Fact]
    public async Task SearchQuery_NoResults_ShowsSearchEmptyState()
    {
        var html = await _factory.CreateClientNoRedirect().GetStringAsync("/?SearchQuery=BrakTakiegoOgloszenia999");

        Assert.Equal(0, CountCards(html));
        Assert.Contains("Brak ogłoszeń spełniających kryteria wyszukiwania.", html);
        Assert.Contains("Pokaż wszystkie ogłoszenia", html);
    }

    [Fact]
    public async Task SortByPriceAsc_AndPriceDesc_OrderCardsProperly()
    {
        var tag = $"P{Guid.NewGuid():N}"[..8];
        var cat = await SeedSearchDatasetAsync(tag);
        var client = _factory.CreateClientNoRedirect();

        var ascHtml = await client.GetStringAsync($"/?CategoryId={cat.Id}&SortBy=price_asc");
        var descHtml = await client.GetStringAsync($"/?CategoryId={cat.Id}&SortBy=price_desc");

        Assert.True(ascHtml.IndexOf($"{tag}-Tani", StringComparison.Ordinal) <
                    ascHtml.IndexOf($"{tag}-Sredni", StringComparison.Ordinal));
        Assert.True(ascHtml.IndexOf($"{tag}-Sredni", StringComparison.Ordinal) <
                    ascHtml.IndexOf($"{tag}-Drogi", StringComparison.Ordinal));

        Assert.True(descHtml.IndexOf($"{tag}-Drogi", StringComparison.Ordinal) <
                    descHtml.IndexOf($"{tag}-Sredni", StringComparison.Ordinal));
        Assert.True(descHtml.IndexOf($"{tag}-Sredni", StringComparison.Ordinal) <
                    descHtml.IndexOf($"{tag}-Tani", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SortByDateAsc_OrdersOldestFirst()
    {
        var tag = $"D{Guid.NewGuid():N}"[..8];
        var cat = await SeedSearchDatasetAsync(tag);

        var html = await _factory.CreateClientNoRedirect().GetStringAsync($"/?CategoryId={cat.Id}&SortBy=date_asc");

        Assert.True(html.IndexOf($"{tag}-Tani", StringComparison.Ordinal) <
                    html.IndexOf($"{tag}-Drogi", StringComparison.Ordinal));
        Assert.True(html.IndexOf($"{tag}-Drogi", StringComparison.Ordinal) <
                    html.IndexOf($"{tag}-Sredni", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pagination_PreservesSearchQueryAndSortBy()
    {
        var tag = $"M{Guid.NewGuid():N}"[..8];
        var user = TestData.MakeUser(email: UniqueEmail());
        var category = TestData.MakeCategory(UniqueName("PagKat"));

        await _factory.SeedAsync(async db =>
        {
            db.Users.Add(user);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            for (var i = 1; i <= 10; i++)
            {
                db.Announcements.Add(TestData.MakeAnnouncement(
                    user.Id, category.Id, $"{tag} Item {i:D2}",
                    createdAt: new DateTime(2026, 4, 1, 10, i, 0, DateTimeKind.Utc),
                    price: i * 10m));
            }
            await db.SaveChangesAsync();
        });

        var html = await _factory.CreateClientNoRedirect()
            .GetStringAsync($"/?SearchQuery={tag}&SortBy=price_asc");

        var paginationHtml = html.Split("pagination")[1];
        Assert.Contains($"SearchQuery={tag}", paginationHtml);
        Assert.Contains("SortBy=price_asc", paginationHtml);
    }

    [Fact]
    public async Task InvalidSortBy_ReturnsOkWithoutError()
    {
        var response = await _factory.CreateClientNoRedirect().GetAsync("/?SortBy=unknown_option");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
