using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio_Phong.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoProjectTypeAndClient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProjectType",
                table: "Videos",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Client",
                table: "Videos",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProjectType",
                table: "Videos");

            migrationBuilder.DropColumn(
                name: "Client",
                table: "Videos");
        }
    }
}
