using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniBoard.Migrations
{
    /// <summary>
    /// Task 20: zdjęcia w ogłoszeniach.
    /// Dodaje opcjonalną kolumnę ImagePath - ścieżkę do pliku zdjęcia w wwwroot/uploads/announcements.
    /// Istniejące ogłoszenia dostają NULL (bez zdjęcia).
    /// </summary>
    public partial class AddAnnouncementImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImagePath",
                table: "Announcements",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImagePath",
                table: "Announcements");
        }
    }
}
