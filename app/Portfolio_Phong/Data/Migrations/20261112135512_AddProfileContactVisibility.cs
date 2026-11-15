using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio_Phong.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileContactVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowEmail",
                table: "PersonalProfiles",
                type: "bit",
                nullable: false,
                defaultValue: true);   // hồ sơ có sẵn: giữ hành vi cũ (email hiện)

            migrationBuilder.AddColumn<bool>(
                name: "ShowPhone",
                table: "PersonalProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShowEmail",
                table: "PersonalProfiles");

            migrationBuilder.DropColumn(
                name: "ShowPhone",
                table: "PersonalProfiles");
        }
    }
}
