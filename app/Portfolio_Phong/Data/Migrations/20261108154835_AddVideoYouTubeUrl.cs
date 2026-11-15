using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio_Phong.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoYouTubeUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "YouTubeUrl",
                table: "Videos",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "YouTubeUrl",
                table: "Videos");
        }
    }
}
