using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MeetingAndTaskManagement_API.Migrations
{
    public partial class AddRoomBookings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(name: "IsRoomBooking", table: "Meetings", type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<int>(name: "ExpectedAttendees", table: "Meetings", type: "int", nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "IsRoomBooking", table: "Meetings");
            migrationBuilder.DropColumn(name: "ExpectedAttendees", table: "Meetings");
        }
    }
}
