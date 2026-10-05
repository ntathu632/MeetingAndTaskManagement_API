using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // SRS 9.1: xử lý chung các lỗi API mà controller không tự xử lý
    public class ApiExceptionFilter : IAsyncExceptionFilter
    {
        public const string LoginMessageKey = "LoginMessage";

        private readonly IAuthCookieService _authCookieService;
        private readonly ITempDataDictionaryFactory _tempDataFactory;

        public ApiExceptionFilter(IAuthCookieService authCookieService, ITempDataDictionaryFactory tempDataFactory)
        {
            _authCookieService = authCookieService;
            _tempDataFactory = tempDataFactory;
        }

        public async Task OnExceptionAsync(ExceptionContext context)
        {
            if (context.Exception is ApiException { Code: ErrorCodes.PasswordChangeRequired })
            {
                // FR-AUTH-06: chưa đổi mật khẩu bắt buộc thì mọi chức năng khác đều bị chặn
                context.Result = new RedirectToActionResult("ChangePassword", "Account", null);
                context.ExceptionHandled = true;
                return;
            }

            if (context.Exception is not ApiException { Status: StatusCodes.Status401Unauthorized } exception)
            {
                return;
            }

            context.Result = await SignOutAndRedirectToLoginAsync(context.HttpContext, _authCookieService, _tempDataFactory, exception);
            context.ExceptionHandled = true;
        }

        // 401 sau khi đã thử refresh: xóa cookie, về trang đăng nhập kèm thông báo
        public static async Task<IActionResult> SignOutAndRedirectToLoginAsync(
            HttpContext httpContext,
            IAuthCookieService authCookieService,
            ITempDataDictionaryFactory tempDataFactory,
            ApiException exception)
        {
            await authCookieService.SignOutAsync();
            tempDataFactory.GetTempData(httpContext)[LoginMessageKey] = exception.Problem.Title;

            var request = httpContext.Request;
            return new RedirectToActionResult("Login", "Account", new { returnUrl = request.Path + request.QueryString });
        }
    }
}
