using MeetingAndTaskManagement_Contracts.DTO.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // SRS 9.1: Layout dựng menu từ GET /auth/me. Gọi trước khi render view để nếu phải refresh token
    // thì cookie mới vẫn ghi được (sau khi response bắt đầu gửi thì không ghi được nữa)
    public class CurrentUserFilter : IAsyncResultFilter
    {
        public const string ItemKey = "CurrentUser";

        private readonly ApiClient _apiClient;
        private readonly IAuthCookieService _authCookieService;
        private readonly ITempDataDictionaryFactory _tempDataFactory;
        private readonly ILogger<CurrentUserFilter> _logger;

        public CurrentUserFilter(ApiClient apiClient, IAuthCookieService authCookieService, ITempDataDictionaryFactory tempDataFactory, ILogger<CurrentUserFilter> logger)
        {
            _apiClient = apiClient;
            _authCookieService = authCookieService;
            _tempDataFactory = tempDataFactory;
            _logger = logger;
        }

        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            if (context.Result is ViewResult && context.HttpContext.User.Identity?.IsAuthenticated == true)
            {
                // Phiên không còn hợp lệ thì currentUser = null và Result đã được thay bằng chuyển hướng về Đăng nhập
                var currentUser = await LoadCurrentUserAsync(context);

                // BR-AUTH-06: chưa đổi mật khẩu bắt buộc thì mọi trang khác chuyển về trang đổi mật khẩu
                var routeValues = context.RouteData.Values;
                var isChangePasswordPage = (string?)routeValues["controller"] == "Account"
                    && (string?)routeValues["action"] == "ChangePassword";
                if (currentUser is { MustChangePassword: true } && !isChangePasswordPage)
                {
                    context.Result = new RedirectToActionResult("ChangePassword", "Account", null);
                }
            }
            // Gọi next() cả khi đã thay Result, nếu không kết quả mới không được thực thi
            await next();
        }

        // Trả null khi phiên không còn hợp lệ; lúc đó context.Result đã được đặt thành chuyển hướng về Đăng nhập
        private async Task<CurrentUserDTO?> LoadCurrentUserAsync(ResultExecutingContext context)
        {
            try
            {
                var currentUser = await _apiClient.GetAsync<CurrentUserDTO>("auth/me");
                context.HttpContext.Items[ItemKey] = currentUser;
                return currentUser;
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status401Unauthorized)
            {
                context.Result = await ApiExceptionFilter.SignOutAndRedirectToLoginAsync(
                    context.HttpContext, _authCookieService, _tempDataFactory, exception);
                return null;
            }
            catch (Exception exception) when (exception is HttpRequestException or ApiException or TaskCanceledException)
            {
                // API không phản hồi (hoặc lỗi khác 401): vẫn hiển thị trang, chỉ không có menu theo vai trò,
                // nhờ vậy trang lỗi chung vẫn dựng được khi API đang sập
                _logger.LogWarning("Không lấy được thông tin người dùng hiện tại: {ExceptionType}", exception.GetType().Name);
                return null;
            }
        }
    }
}
