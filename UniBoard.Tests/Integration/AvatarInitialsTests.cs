using UniBoard.Tests.Helpers;

namespace UniBoard.Tests.Integration;

public class AvatarInitialsTests : IClassFixture<UniBoardFactory>
{
    private readonly UniBoardFactory _factory;

    public AvatarInitialsTests(UniBoardFactory factory) => _factory = factory;

    [Theory]
    [InlineData("", "", "U")]
    [InlineData("jan", "", "J")]
    [InlineData("", "kowalski", "K")]
    [InlineData("jan", "kowalski", "JK")]
    public async Task Avatar_ShowsInitials_WithoutNullChars(string first, string last, string expected)
    {
        var user = TestData.MakeUser(first: first, last: last);
        await _factory.SeedAsync(async db =>
        {
            db.Users.Add(user);
            await db.SaveChangesAsync();
        });

        var html = await _factory.CreateClientFor(user.Id).GetStringAsync("/");

        Assert.False(html.Contains('\0'), "W HTML są znaki '\\0'.");
        Assert.Matches($@"rounded-circle[^>]*>\s*{expected}\s*</span>", html);
    }
}
