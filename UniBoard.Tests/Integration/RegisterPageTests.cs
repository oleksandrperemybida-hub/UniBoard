using System.Net;
using Microsoft.EntityFrameworkCore;
using UniBoard.Models;

namespace UniBoard.Tests.Integration;

/// <summary>Task 28: Testy integracyjne strony /Identity/Account/Register.</summary>
public class RegisterPageTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public RegisterPageTests(UniBoardFactory factory) => _factory = factory;

    [Fact]
    public async Task GetRegister_ShowsUniversityEmailHint()
    {
        using var client = _factory.CreateClientNoRedirect();

        var html = await client.GetStringAsync("/Identity/Account/Register");

        Assert.Contains("@student.po.edu.pl", html);
        Assert.Contains("@po.edu.pl", html);
    }

    [Fact]
    public async Task PostRegister_NonUniversityEmail_ReturnsValidationError_AndDoesNotCreateUser()
    {
        using var client = _factory.CreateClientNoRedirect();
        var token = await UniBoardFactory.GetAntiforgeryTokenAsync(client, "/Identity/Account/Register");
        var email = $"user-{Guid.NewGuid():N}@gmail.com";

        var response = await client.PostAsync("/Identity/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = "Password1!",
            ["Input.ConfirmPassword"] = "Password1!",
            ["__RequestVerificationToken"] = token
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Rejestracja jest możliwa tylko przy użyciu uczelnianego adresu e-mail (@student.po.edu.pl lub @po.edu.pl).", WebUtility.HtmlDecode(html));

        var exists = await _factory.QueryAsync(db => db.Users.AnyAsync(u => u.Email == email));
        Assert.False(exists);
    }

    [Theory]
    [InlineData("student.po.edu.pl")]
    [InlineData("PO.EDU.PL")]
    public async Task PostRegister_UniversityEmail_CreatesUser(string domain)
    {
        using var client = _factory.CreateClientNoRedirect();
        var token = await UniBoardFactory.GetAntiforgeryTokenAsync(client, "/Identity/Account/Register");
        var email = $"u{Guid.NewGuid():N}@{domain}";

        var response = await client.PostAsync("/Identity/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = "Password1!",
            ["Input.ConfirmPassword"] = "Password1!",
            ["__RequestVerificationToken"] = token
        }));

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);

        var created = await _factory.QueryAsync(db => db.Users.FirstOrDefaultAsync(u => u.Email == email));
        Assert.NotNull(created);
    }
}
