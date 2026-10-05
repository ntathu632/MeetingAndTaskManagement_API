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
            if (context.Exception is not ApiException { Status: StatusCodes.Status401Unauthorized } exception)
            {
                return;
            }

            // 401 sau khi đã thử refresh: xóa cookie, về trang đăng nhập kèm thông báo
            await _authCookieService.SignOutAsync();
            _tempDataFactory.GetTempData(context.HttpContext)[LoginMessageKey] = exception.Problem.Title;

            var request = context.HttpContext.Request;
            context.Result = new RedirectToActionResult("Login", "Account", new { returnUrl = request.Path + request.QueryString });
            context.ExceptionHandled = true;
        }
    }
}
