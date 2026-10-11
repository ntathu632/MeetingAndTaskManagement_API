using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MeetingAndTaskManagement_API.Migrations
{
    /// <inheritdoc />
    public partial class FixDemoTaskPriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hai công việc demo được khai báo ưu tiên Thấp nhưng CSDL đã điền Trung bình (giá trị mặc định của cột) lúc khởi tạo
            migrationBuilder.Sql(@"
UPDATE t
SET t.Priority = N'Low'
FROM Tasks t
JOIN AspNetUsers u ON u.Id = t.AssigneeId
WHERE t.Priority = N'Medium'
  AND ((t.Title = N'Viết tài liệu hướng dẫn sử dụng' AND u.Email = N'ndtthu@gmail.com')
    OR (t.Title = N'Soạn thư cảm ơn gửi khách hàng' AND u.Email = N'ha.vo@mtms.local'));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
