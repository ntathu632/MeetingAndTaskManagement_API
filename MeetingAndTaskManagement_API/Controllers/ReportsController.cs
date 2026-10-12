using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Reports;
using MeetingAndTaskManagement_Contracts.DTO.Reports;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 104 → 107 (FR-RPT-02, 03, 05, 04). Phạm vi xem theo BR-RPT-03 do Service kiểm tra
    [ApiController]
    [Route("api/v1/reports")]
    [Authorize]
    public class ReportsController : ControllerBase
    {
        private readonly IReportService _reportService;

        public ReportsController(IReportService reportService)
        {
            _reportService = reportService;
        }

        [HttpGet("tasks")]
        public async Task<ActionResult<TaskReportDTO>> GetTaskReport([FromQuery] TaskReportQueryDTO query)
        {
            return Ok(await _reportService.GetTaskReportAsync(GetUserId(), IsAdmin(), query));
        }

        [HttpGet("meetings")]
        public async Task<ActionResult<MeetingReportDTO>> GetMeetingReport([FromQuery] MeetingReportQueryDTO query)
        {
            return Ok(await _reportService.GetMeetingReportAsync(GetUserId(), IsAdmin(), query));
        }

        [HttpGet("rooms")]
        public async Task<ActionResult<RoomReportDTO>> GetRoomReport([FromQuery] RoomReportQueryDTO query)
        {
            return Ok(await _reportService.GetRoomReportAsync(IsAdmin(), query));
        }

        // FR-RPT-04: xuất Excel, cùng tham số và cùng phạm vi xem với báo cáo trên màn hình
        [HttpGet("tasks/export")]
        public async Task<IActionResult> ExportTaskReport([FromQuery] TaskReportQueryDTO query)
        {
            var report = await _reportService.GetTaskReportAsync(GetUserId(), IsAdmin(), query);
            return ExcelFile(ReportExcelWriter.WriteTaskReport(report), "bao-cao-cong-viec", report.From, report.To);
        }

        [HttpGet("meetings/export")]
        public async Task<IActionResult> ExportMeetingReport([FromQuery] MeetingReportQueryDTO query)
        {
            var report = await _reportService.GetMeetingReportAsync(GetUserId(), IsAdmin(), query);
            return ExcelFile(ReportExcelWriter.WriteMeetingReport(report), "bao-cao-cuoc-hop", report.From, report.To);
        }

        [HttpGet("rooms/export")]
        public async Task<IActionResult> ExportRoomReport([FromQuery] RoomReportQueryDTO query)
        {
            var report = await _reportService.GetRoomReportAsync(IsAdmin(), query);
            return ExcelFile(ReportExcelWriter.WriteRoomReport(report), "bao-cao-su-dung-phong", report.From, report.To);
        }

        private FileContentResult ExcelFile(byte[] content, string name, DateOnly from, DateOnly to)
        {
            return File(content, ReportExcelWriter.ContentType, $"{name}-{from:yyyyMMdd}-{to:yyyyMMdd}.xlsx");
        }

        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
