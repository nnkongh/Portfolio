using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio_Phong.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoGenreAndProductionPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Genre",
                table: "Videos",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductionPeriod",
                table: "Videos",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Genre",
                table: "Videos");

            migrationBuilder.DropColumn(
                name: "ProductionPeriod",
                table: "Videos");
        }
    }
}
