using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UniBoard.Data;
using UniBoard.Models;
using UniBoard.Tests.Helpers;
using CreateModel = UniBoard.Pages.Announcements.CreateModel;
using EditModel = UniBoard.Pages.Announcements.EditModel;

namespace UniBoard.Tests.Unit;

/// <summary>Task 11: edycja własnego ogłoszenia - tylko autor może edytować (logika EditModel).</summary>
public class EditModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly IServiceScope _scope;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public EditModelTests()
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

    private static readonly DateTime OriginalCreatedAt = new(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);

    private EditModel Build(string? userId) => new EditModel(_db, _users).Attach(userId);

    private async Task<(ApplicationUser Author, Category Category, Announcement Announcement)> SeedAsync()
    {
        var (author, category) = await TestData.SeedBasicsAsync(_db);
        var announcement = TestData.MakeAnnouncement(
            author.Id, category.Id, "Stary tytul", OriginalCreatedAt, 250m, "stary@test.pl");
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();
        return (author, category, announcement);
    }

    /// <summary>Wczytuje ogłoszenie świeżym kontekstem - widać to, co naprawdę jest w bazie.</summary>
    private async Task<Announcement> ReloadAsync(int id)
    {
        using var scope = _host.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Announcements.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    private static void FillForm(EditModel model, int categoryId, string title = "  Nowy tytul  ")
    {
        model.Input = new CreateModel.AnnouncementInput
        {
            Title = title,
            Description = "  Nowy opis  ",
            Price = 300m,
            Contact = "  nowy@test.pl  ",
            CategoryId = categoryId
        };
    }

    // ---------- atrybuty ----------

    [Fact]
    public void EditPage_RequiresLogin()
        => Assert.NotEmpty(typeof(EditModel).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));

    [Fact]
    public void Form_DoesNotExposeAuthorOrDate_ProtectionAgainstOverposting()
    {
        var names = typeof(CreateModel.AnnouncementInput).GetProperties().Select(p => p.Name).OrderBy(n => n);
        Assert.Equal(new[] { "CategoryId", "Contact", "Description", "Price", "Title" }, names);
    }

    // ---------- OnGet ----------

    [Fact]
    public async Task OnGet_UnknownId_ReturnsNotFound()
    {
        var (author, _, _) = await SeedAsync();

        var result = await Build(author.Id).OnGetAsync(99999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnGet_Author_ReturnsPage_WithFormFilledWithCurrentData()
    {
        var (author, category, announcement) = await SeedAsync();
        _db.Categories.Add(TestData.MakeCategory("Inne"));
        await _db.SaveChangesAsync();
        var model = Build(author.Id);

        var result = await model.OnGetAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.Equal(announcement.Id, model.Id);
        Assert.Equal(OriginalCreatedAt, model.CreatedAt);
        Assert.Equal("Stary tytul", model.Input.Title);
        Assert.Equal("Opis ogloszenia", model.Input.Description);
        Assert.Equal(250m, model.Input.Price);
        Assert.Equal("stary@test.pl", model.Input.Contact);
        Assert.Equal(category.Id, model.Input.CategoryId);
        Assert.Equal(2, model.Categories.Count());
    }

    [Fact]
    public async Task OnGet_AnotherUser_ReturnsForbid()
    {
        var (_, _, announcement) = await SeedAsync();

        var result = await Build("ktos-inny").OnGetAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task OnGet_AnonymousPrincipal_ReturnsForbid()
    {
        var (_, _, announcement) = await SeedAsync();

        var result = await Build(null).OnGetAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
    }

    // ---------- OnPost: poprawna edycja ----------

    [Fact]
    public async Task OnPost_Author_UpdatesFields_KeepsAuthorAndDate_AndRedirectsToDetails()
    {
        var (author, category, announcement) = await SeedAsync();
        var other = TestData.MakeCategory("Korepetycje");
        _db.Categories.Add(other);
        await _db.SaveChangesAsync();
        var model = Build(author.Id);
        FillForm(model, other.Id);
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        var redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("./Details", redirect.PageName);
        Assert.Equal(announcement.Id, Assert.IsType<int>(redirect.RouteValues!["id"]));
        Assert.Equal("Zmiany w ogłoszeniu zostały zapisane.", model.TempData["Message"]);

        var saved = await ReloadAsync(announcement.Id);
        Assert.Equal("Nowy tytul", saved.Title);                  // spacje przycięte
        Assert.Equal("Nowy opis", saved.Description);
        Assert.Equal(300m, saved.Price);
        Assert.Equal("nowy@test.pl", saved.Contact);
        Assert.Equal(other.Id, saved.CategoryId);
        Assert.Equal(author.Id, saved.AuthorId);                  // autor bez zmian
        Assert.Equal(OriginalCreatedAt, saved.CreatedAt);         // data dodania bez zmian
        Assert.NotEqual(category.Id, saved.CategoryId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task OnPost_PriceCanBeChangedToFreeOrZero(int? price)
    {
        var (author, category, announcement) = await SeedAsync();
        var model = Build(author.Id);
        FillForm(model, category.Id);
        model.Input.Price = price;
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal((decimal?)price, (await ReloadAsync(announcement.Id)).Price);
    }

    // ---------- OnPost: odmowa i błędy ----------

    [Fact]
    public async Task OnPost_UnknownId_ReturnsNotFound()
    {
        var (author, category, _) = await SeedAsync();
        var model = Build(author.Id);
        FillForm(model, category.Id);

        var result = await model.OnPostAsync(99999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnPost_AnotherUser_ReturnsForbid_AndChangesNothing()
    {
        var (_, category, announcement) = await SeedAsync();
        var model = Build("ktos-inny");
        FillForm(model, category.Id);
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        var saved = await ReloadAsync(announcement.Id);
        Assert.Equal("Stary tytul", saved.Title);
        Assert.Equal("stary@test.pl", saved.Contact);
    }

    [Fact]
    public async Task OnPost_AnonymousPrincipal_ReturnsForbid_AndChangesNothing()
    {
        var (_, category, announcement) = await SeedAsync();
        var model = Build(null);
        FillForm(model, category.Id);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Equal("Stary tytul", (await ReloadAsync(announcement.Id)).Title);
    }

    [Fact]
    public async Task OnPost_UnknownCategory_ReturnsPageWithError_AndChangesNothing()
    {
        var (author, _, announcement) = await SeedAsync();
        var model = Build(author.Id);
        FillForm(model, categoryId: 9999);
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.True(model.ModelState.ContainsKey("Input.CategoryId"));
        Assert.NotNull(model.Categories);
        Assert.Equal(announcement.Id, model.Id);                  // formularz można wyświetlić ponownie
        Assert.Equal("Stary tytul", (await ReloadAsync(announcement.Id)).Title);
    }

    [Fact]
    public async Task OnPost_InvalidModel_ReturnsPage_AndChangesNothing()
    {
        var (author, category, announcement) = await SeedAsync();
        var model = Build(author.Id);
        FillForm(model, category.Id, title: "");
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.False(model.ModelState.IsValid);
        Assert.Equal("Stary tytul", (await ReloadAsync(announcement.Id)).Title);
    }

    // ---------- znany błąd (ten sam co BUG-05 przy dodawaniu) ----------

    [Fact]
    [Trait("Category", "KnownBug")]
    public async Task BUG07_OnPost_TitleShorterThanMinimumAfterTrim_ShouldBeRejected()
    {
        var (author, category, announcement) = await SeedAsync();
        var model = Build(author.Id);
        FillForm(model, category.Id, title: " ab ");
        model.ValidateInto(model.Input);

        var result = await model.OnPostAsync(announcement.Id);

        Assert.IsType<PageResult>(result);
        Assert.Equal("Stary tytul", (await ReloadAsync(announcement.Id)).Title);
    }
}
