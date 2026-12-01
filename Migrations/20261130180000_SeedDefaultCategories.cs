using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniBoard.Migrations
{
    /// <summary>
    /// Task 13: kategorie domyślne w bazie.
    /// Wstawia 6 startowych kategorii przez migrację (wcześniej robił to DbSeeder przy starcie aplikacji).
    /// Każda kategoria jest dodawana tylko wtedy, gdy kategorii o tej nazwie jeszcze nie ma,
    /// więc migracja działa także na bazach, w których DbSeeder już je utworzył.
    /// </summary>
    public partial class SeedDefaultCategories : Migration
    {
        public static readonly string[] DefaultCategoryNames =
        {
            "Książki i notatki",
            "Elektronika",
            "Mieszkania i pokoje",
            "Korepetycje",
            "Wydarzenia",
            "Inne"
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var name in DefaultCategoryNames)
            {
                var sqlName = ToSqlLiteral(name);
                migrationBuilder.Sql(
                    $"IF NOT EXISTS (SELECT 1 FROM [Categories] WHERE [Name] = {sqlName}) " +
                    $"INSERT INTO [Categories] ([Name]) VALUES ({sqlName});");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Usuwamy tylko kategorie domyślne bez ogłoszeń - klucz obcy ma Restrict,
            // a ogłoszeń użytkowników nie kasujemy przy cofaniu migracji.
            foreach (var name in DefaultCategoryNames)
            {
                migrationBuilder.Sql(
                    $"DELETE FROM [Categories] WHERE [Name] = {ToSqlLiteral(name)} " +
                    "AND NOT EXISTS (SELECT 1 FROM [Announcements] a WHERE a.[CategoryId] = [Categories].[Id]);");
            }
        }

        private static string ToSqlLiteral(string value) => "N'" + value.Replace("'", "''") + "'";
    }
}
