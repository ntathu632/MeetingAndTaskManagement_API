using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    [ApiController]
    [Route("api/v1/admin/settings")]
    [Authorize(Roles = nameof(Role.Admin))]
    public class AdminSettingsController : ControllerBase
    {
        private readonly ISystemSettingsService _settingsService;

        public AdminSettingsController(ISystemSettingsService settingsService)
        {
            _settingsService = settingsService;
        }

        // FR-SYS-02
        [HttpGet]
        public async Task<ActionResult<SystemSettingsDTO>> Get()
        {
            return Ok(await _settingsService.GetAsync());
        }

        // FR-SYS-02
        [HttpPut]
        public async Task<ActionResult<SystemSettingsDTO>> Update(SystemSettingsDTO request)
        {
            var adminId = int.Parse(User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);
            return Ok(await _settingsService.UpdateAsync(request, adminId));
        }
    }
}
