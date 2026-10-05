using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Auth;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MeetingAndTaskManagement_API.CustomActionFilter
{
    // FR-AUTH-06, BR-AUTH-06
    public class PasswordChangeRequiredFilter : IAsyncActionFilter
    {
        private readonly IUserAuthStateService _userAuthStateService;

        public PasswordChangeRequiredFilter(IUserAuthStateService userAuthStateService)
        {
            _userAuthStateService = userAuthStateService;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var isAllowed = context.ActionDescriptor.EndpointMetadata.OfType<AllowWhenPasswordChangeRequiredAttribute>().Any();
            var userIdValue = context.HttpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!isAllowed && int.TryParse(userIdValue, out var userId))
            {
                var state = await _userAuthStateService.GetAsync(userId);
                if (state?.MustChangePassword == true)
                {
                    throw new AppException(ErrorCodes.PasswordChangeRequired);
                }
            }

            await next();
        }
    }
}
