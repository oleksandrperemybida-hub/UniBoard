using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniBoard.Migrations
{
    /// <summary>
    /// Task 21: panel "Moje ogłoszenia".
    /// Dodaje kolumnę IsOutdated - autor może oznaczyć ogłoszenie jako nieaktualne.
    /// Istniejące ogłoszenia dostają false (aktualne).
    /// </summary>
    public partial class AddAnnouncementOutdated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsOutdated",
                table: "Announcements",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsOutdated",
                table: "Announcements");
        }
    }
}
