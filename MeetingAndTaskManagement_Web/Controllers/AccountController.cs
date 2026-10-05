using System.Text.Json;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-01: đăng nhập, đăng xuất (FR-AUTH-01, 03, 07); SCR-03: đổi mật khẩu (FR-AUTH-05, 06)
    public class AccountController : Controller
    {
        public const string SuccessMessageKey = "SuccessMessage";

        private readonly ApiClient _apiClient;
        private readonly IAuthCookieService _authCookieService;

        public AccountController(ApiClient apiClient, IAuthCookieService authCookieService)
        {
            _apiClient = apiClient;
            _authCookieService = authCookieService;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectAfterLogin(returnUrl);
            }

            ViewData["ReturnUrl"] = returnUrl;
            ViewData["LoginMessage"] = TempData[ApiExceptionFilter.LoginMessageKey];
            return View(new LoginRequestDTO());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginRequestDTO model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            AuthTokenDTO tokens;
            try
            {
                tokens = await _apiClient.PostAsync<AuthTokenDTO>("auth/login", model);
            }
            catch (ApiException exception) when (TryGetLoginError(exception, out var message))
            {
                ModelState.AddModelError(string.Empty, message);
                model.Password = string.Empty;
                return View(model);
            }

            var user = await _apiClient.GetAsync<CurrentUserDTO>("auth/me", tokens.AccessToken);
            await _authCookieService.SignInAsync(tokens, user, model.RememberMe);

            // BR-AUTH-06: mật khẩu tạm phải đổi trước khi dùng các trang khác
            if (tokens.MustChangePassword)
            {
                return RedirectToAction("ChangePassword", "Account");
            }
            return RedirectAfterLogin(returnUrl);
        }

        // SCR-03 (FR-AUTH-05, 06): đổi mật khẩu, kể cả lần đổi bắt buộc
        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordViewModel());
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await _apiClient.PostAsync("auth/change-password", new ChangePasswordRequestDTO
                {
                    CurrentPassword = model.CurrentPassword,
                    NewPassword = model.NewPassword
                });
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.InvalidCurrentPassword)
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), exception.Problem.Title);
                return View(model);
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.WeakPassword)
            {
                // Detail của API nêu lý do cụ thể (quá ngắn, phổ biến, chứa thông tin cá nhân...)
                ModelState.AddModelError(nameof(model.NewPassword), exception.Problem.Detail ?? exception.Problem.Title);
                return View(model);
            }

            TempData[SuccessMessageKey] = "Đổi mật khẩu thành công";
            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                try
                {
                    await _apiClient.PostAsync("auth/logout");
                }
                catch (ApiException)
                {
                    // Phiên đã hết hạn hoặc bị thu hồi phía API thì vẫn xóa cookie như bình thường
                }
            }

            await _authCookieService.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        private IActionResult RedirectAfterLogin(string? returnUrl)
        {
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction("Index", "Home");
        }

        // UC-01 luồng 3a, 4a, 4b: các lỗi đăng nhập hiển thị ngay trên form
        private static bool TryGetLoginError(ApiException exception, out string message)
        {
            switch (exception.Code)
            {
                case ErrorCodes.InvalidCredentials:
                    message = exception.Problem.Title;
                    return true;
                case ErrorCodes.AccountDisabled:
                    message = $"{exception.Problem.Title}, liên hệ quản trị viên";
                    return true;
                case ErrorCodes.AccountLocked:
                    message = exception.Problem.Title;
                    if (exception.Problem.Extensions.TryGetValue("lockoutEnd", out var lockoutEnd)
                        && lockoutEnd.ValueKind == JsonValueKind.String
                        && lockoutEnd.TryGetDateTime(out var unlockTime))
                    {
                        message += $", mở khóa lúc {unlockTime.ToLocalTime():HH:mm dd/MM/yyyy}";
                    }
                    return true;
                default:
                    message = string.Empty;
                    return false;
            }
        }
    }
}
