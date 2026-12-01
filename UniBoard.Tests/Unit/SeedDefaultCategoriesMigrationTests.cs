using Microsoft.EntityFrameworkCore.Migrations.Operations;
using UniBoard.Migrations;

namespace UniBoard.Tests.Unit;

/// <summary>
/// Task 13: kategorie domyślne w bazie - migracja SeedDefaultCategories.
/// Migracja używa T-SQL (SQL Server), więc tu sprawdzamy wygenerowane polecenia,
/// a nie wykonujemy ich na SQLite.
/// </summary>
public class SeedDefaultCategoriesMigrationTests
{
    private static readonly string[] ExpectedNames =
        { "Książki i notatki", "Elektronika", "Mieszkania i pokoje", "Korepetycje", "Wydarzenia", "Inne" };

    private static List<string> Sql(IReadOnlyList<MigrationOperation> operations)
        => operations.OfType<SqlOperation>().Select(o => o.Sql).ToList();

    private static SeedDefaultCategories CreateMigration()
        => new() { ActiveProvider = "Microsoft.EntityFrameworkCore.SqlServer" };

    [Fact]
    public void DefaultCategoryNames_AreTheSixStartCategories()
    {
        Assert.Equal(ExpectedNames, SeedDefaultCategories.DefaultCategoryNames);
    }

    [Fact]
    public void Up_InsertsEveryDefaultCategory_OnlyWhenItDoesNotExist()
    {
        var sql = Sql(CreateMigration().UpOperations);

        Assert.Equal(ExpectedNames.Length, sql.Count);
        foreach (var name in ExpectedNames)
        {
            var statement = Assert.Single(sql, s => s.Contains($"N'{name}'"));
            Assert.StartsWith("IF NOT EXISTS", statement);
            Assert.Contains("INSERT INTO [Categories]", statement);
        }
    }

    [Fact]
    public void Up_DoesNotChangeSchema()
    {
        Assert.All(CreateMigration().UpOperations, op => Assert.IsType<SqlOperation>(op));
    }

    [Fact]
    public void Down_DeletesOnlyDefaultCategoriesWithoutAnnouncements()
    {
        var sql = Sql(CreateMigration().DownOperations);

        Assert.Equal(ExpectedNames.Length, sql.Count);
        Assert.All(sql, s =>
        {
            Assert.StartsWith("DELETE FROM [Categories]", s);
            Assert.Contains("NOT EXISTS (SELECT 1 FROM [Announcements]", s);
        });
    }
}
