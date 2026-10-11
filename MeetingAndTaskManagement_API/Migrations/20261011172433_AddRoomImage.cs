using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MeetingAndTaskManagement_API.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageFile",
                table: "Rooms",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageFile",
                table: "Rooms");
        }
    }
}
