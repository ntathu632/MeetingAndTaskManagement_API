using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Projects;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    [ApiController]
    [Route("api/v1/projects")]
    [Authorize]
    public class ProjectsController : ControllerBase
    {
        private readonly IProjectService _projectService;

        public ProjectsController(IProjectService projectService)
        {
            _projectService = projectService;
        }

        // FR-PRJ-05
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<ProjectListItemDTO>>> GetList([FromQuery] ProjectQueryDTO query)
        {
            return Ok(await _projectService.GetListAsync(GetUserId(), IsAdmin(), query));
        }

        // FR-PRJ-01: chỉ Manager và Admin (SRS 3A)
        [HttpPost]
        [Authorize(Roles = nameof(Role.Manager) + "," + nameof(Role.Admin))]
        public async Task<ActionResult<ProjectDTO>> Create(SaveProjectRequestDTO request)
        {
            var result = await _projectService.CreateAsync(GetUserId(), request);
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Project.Id }, result.Project);
        }

        // FR-PRJ-05
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProjectDTO>> Get(int id)
        {
            return RespondWith(await _projectService.GetAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-PRJ-02: bắt buộc If-Match
        [HttpPut("{id:int}")]
        public async Task<ActionResult<ProjectDTO>> Update(int id, SaveProjectRequestDTO request)
        {
            return RespondWith(await _projectService.UpdateAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // FR-PRJ-03: bắt buộc If-Match
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult<ProjectDTO>> ChangeStatus(int id, ChangeProjectStatusRequestDTO request)
        {
            return RespondWith(await _projectService.ChangeStatusAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request.Status!.Value));
        }

        // FR-PRJ-07: bắt buộc If-Match
        [HttpPost("{id:int}/archive")]
        public async Task<ActionResult<ProjectDTO>> Archive(int id)
        {
            return RespondWith(await _projectService.SetArchivedAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), archived: true));
        }

        // FR-PRJ-07: bắt buộc If-Match
        [HttpPost("{id:int}/unarchive")]
        public async Task<ActionResult<ProjectDTO>> Unarchive(int id)
        {
            return RespondWith(await _projectService.SetArchivedAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), archived: false));
        }

        // FR-PRJ-06
        [HttpGet("{id:int}/progress")]
        public async Task<ActionResult<ProjectProgressDTO>> GetProgress(int id)
        {
            return Ok(await _projectService.GetProgressAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-PRJ-04
        [HttpGet("{id:int}/members")]
        public async Task<ActionResult<List<ProjectMemberDTO>>> GetMembers(int id)
        {
            return Ok(await _projectService.GetMembersAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-PRJ-04: dữ liệu con nên không cần If-Match
        [HttpPost("{id:int}/members")]
        public async Task<ActionResult<List<ProjectMemberDTO>>> AddMembers(int id, AddProjectMembersRequestDTO request)
        {
            return Ok(await _projectService.AddMembersAsync(id, GetUserId(), IsAdmin(), request));
        }

        // FR-PRJ-04: đổi vai trò trong dự án
        [HttpPut("{id:int}/members/{userId:int}")]
        public async Task<ActionResult<List<ProjectMemberDTO>>> ChangeMemberRole(int id, int userId, ChangeProjectMemberRoleRequestDTO request)
        {
            return Ok(await _projectService.ChangeMemberRoleAsync(id, GetUserId(), IsAdmin(), userId, request.ProjectRole!.Value));
        }

        // FR-PRJ-04
        [HttpDelete("{id:int}/members/{userId:int}")]
        public async Task<IActionResult> RemoveMember(int id, int userId)
        {
            await _projectService.RemoveMemberAsync(id, GetUserId(), IsAdmin(), userId);
            return NoContent();
        }

        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Trả 200 kèm chi tiết dự án và ETag mới
        private ActionResult<ProjectDTO> RespondWith(ProjectGetResult result)
        {
            Response.Headers.ETag = result.ETag;
            return Ok(result.Project);
        }

        private byte[] GetExpectedRowVersion()
        {
            var header = Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(header))
            {
                throw new AppException(ErrorCodes.PreconditionRequired);
            }

            var value = header.Trim();
            if (value.StartsWith("W/", StringComparison.Ordinal))
            {
                value = value[2..];
            }
            value = value.Trim('"');

            var buffer = new byte[16];
            return Convert.TryFromBase64String(value, buffer, out var written) && written == 8
                ? buffer[..written]
                : throw new AppException(ErrorCodes.ValidationError, "Giá trị If-Match không hợp lệ");
        }

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
