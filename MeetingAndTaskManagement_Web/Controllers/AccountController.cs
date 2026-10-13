using System.Text.Json;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models.Account;
using MeetingAndTaskManagement_Web.Navigation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-01: đăng nhập, đăng xuất (FR-AUTH-01, 03, 07); SCR-03: đổi mật khẩu (FR-AUTH-05, 06); SCR-04: hồ sơ cá nhân (FR-AUTH-08)
    public class AccountController : Controller
    {
        public const string SuccessMessageKey = "SuccessMessage";
        public const string ErrorMessageKey = "ErrorMessage";

        // BR-FILE-02: ảnh tối đa 2 MB (kiểm tra trong action, không dùng RequestSizeLimit vì vượt giới hạn đó sẽ gây lỗi 500)
        private const long AvatarMaxBytes = 2 * 1024 * 1024;

        private readonly ApiClient _apiClient;
        private readonly IAuthCookieService _authCookieService;

        public AccountController(ApiClient apiClient, IAuthCookieService authCookieService)
        {
            _apiClient = apiClient;
            _authCookieService = authCookieService;
        }

        // Hiện form đăng nhập; đã đăng nhập rồi thì chuyển thẳng về trang phù hợp với vai trò
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectAfterLogin(returnUrl, User.IsInRole("Admin"));
            }

            ViewData["ReturnUrl"] = returnUrl;
            ViewData["LoginMessage"] = TempData[ApiExceptionFilter.LoginMessageKey];
            return View(new LoginRequestDTO());
        }

        // Gửi email/mật khẩu sang API, nhận token rồi ghi vào cookie đăng nhập của Web (trình duyệt không giữ token trực tiếp)
        [HttpPost]
        [AllowAnonymous]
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
            return RedirectAfterLogin(returnUrl, user.Role == "Admin");
        }

        // SCR-02 (FR-AUTH-04): quên mật khẩu. Luôn báo như nhau dù email có tồn tại hay không
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword() => View(new ForgotPasswordRequestDTO());

        // Gửi yêu cầu quên mật khẩu sang API; luôn hiện trang "đã gửi" dù email có tồn tại hay không
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequestDTO model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            await _apiClient.PostAsync("auth/forgot-password", model);
            ViewData["Sent"] = true;
            return View(model);
        }

        // Mở từ liên kết trong email: thiếu email hoặc token thì báo liên kết không hợp lệ
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string? email, string? token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                ViewData["InvalidLink"] = true;
                return View(new ResetPasswordViewModel());
            }

            return View(new ResetPasswordViewModel { Email = email, Token = token });
        }

        // Đặt mật khẩu mới bằng token trong email, thành công thì về trang đăng nhập
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await _apiClient.PostAsync("auth/reset-password", new ResetPasswordRequestDTO
                {
                    Email = model.Email,
                    Token = model.Token,
                    NewPassword = model.NewPassword
                });
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.InvalidResetToken)
            {
                ViewData["InvalidLink"] = true;
                return View(model);
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.WeakPassword)
            {
                // Detail của API nêu lý do cụ thể (quá ngắn, phổ biến, chứa thông tin cá nhân...)
                ModelState.AddModelError(nameof(model.NewPassword), exception.Problem.Detail ?? exception.Problem.Title);
                model.NewPassword = string.Empty;
                model.ConfirmNewPassword = string.Empty;
                return View(model);
            }

            TempData[SuccessMessageKey] = "Đã đặt lại mật khẩu. Vui lòng đăng nhập bằng mật khẩu mới.";
            return RedirectToAction(nameof(Login));
        }

        // SCR-03 (FR-AUTH-05, 06): đổi mật khẩu, kể cả lần đổi bắt buộc
        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return ChangePasswordView(new ChangePasswordViewModel());
        }

        // Admin có khu quản trị riêng nên trang đổi mật khẩu dùng bản giao diện trong khu quản trị; các vai trò khác dùng giao diện người dùng
        private IActionResult ChangePasswordView(ChangePasswordViewModel model)
        {
            return User.IsInRole("Admin")
                ? View("~/Areas/Admin/Views/Account/ChangePassword.cshtml", model)
                : View(model);
        }

        // Đổi mật khẩu qua API; sai mật khẩu hiện tại hoặc mật khẩu mới yếu thì báo lỗi ngay tại ô tương ứng
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return ChangePasswordView(model);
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
                return ChangePasswordView(model);
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.WeakPassword)
            {
                // Detail của API nêu lý do cụ thể (quá ngắn, phổ biến, chứa thông tin cá nhân...)
                ModelState.AddModelError(nameof(model.NewPassword), exception.Problem.Detail ?? exception.Problem.Title);
                return ChangePasswordView(model);
            }

            TempData[SuccessMessageKey] = "Đổi mật khẩu thành công";
            return RedirectToAction("Index", "Home");
        }

        // Thu hồi refresh token phía API rồi xóa cookie đăng nhập
        [HttpPost]
        [AllowAnonymous]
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

        // SCR-04 (FR-AUTH-08): hồ sơ cá nhân và ảnh đại diện
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            return ProfileView(ToProfileViewModel(await _apiClient.GetAsync<UserDTO>("profile")));
        }

        // Lưu họ tên, số điện thoại, chức vụ; email, phòng ban, vai trò chỉ xem nên không gửi lên
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<UserDTO>("profile", new UpdateProfileRequestDTO
                    {
                        FullName = model.FullName,
                        PhoneNumber = model.PhoneNumber,
                        Position = model.Position
                    });
                    TempData[SuccessMessageKey] = "Đã cập nhật hồ sơ";
                    return RedirectToAction(nameof(Profile));
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            // Các trường chỉ hiển thị không đi theo form nên nạp lại từ API
            var current = ToProfileViewModel(await _apiClient.GetAsync<UserDTO>("profile"));
            model.Id = current.Id;
            model.Email = current.Email;
            model.DepartmentName = current.DepartmentName;
            model.RoleName = current.RoleName;
            model.HasAvatar = current.HasAvatar;
            return ProfileView(model);
        }

        // Admin có khu quản trị riêng nên trang hồ sơ dùng bản giao diện trong khu quản trị; các vai trò khác dùng giao diện người dùng
        private IActionResult ProfileView(ProfileViewModel model)
        {
            return User.IsInRole("Admin")
                ? View("~/Areas/Admin/Views/Account/Profile.cshtml", model)
                : View(model);
        }

        // BR-FILE-02: png/jpg, tối đa 2 MB. API kiểm tra lại đuôi tệp, MIME và chữ ký tệp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadAvatar(IFormFile? avatar)
        {
            if (avatar == null || avatar.Length == 0)
            {
                TempData[ErrorMessageKey] = "Vui lòng chọn một ảnh";
                return RedirectToAction(nameof(Profile));
            }
            if (avatar.Length > AvatarMaxBytes)
            {
                TempData[ErrorMessageKey] = "Ảnh vượt quá 2 MB";
                return RedirectToAction(nameof(Profile));
            }

            using var buffer = new MemoryStream();
            await avatar.CopyToAsync(buffer);
            try
            {
                await _apiClient.PutFileAsync<UserDTO>("profile/avatar", "file", avatar.FileName, avatar.ContentType, buffer.ToArray());
                TempData[SuccessMessageKey] = "Đã cập nhật ảnh đại diện";
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                TempData[ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
            }
            return RedirectToAction(nameof(Profile));
        }

        // Ảnh đại diện lấy từ API (cần token) rồi trả cho trình duyệt; trình duyệt không gọi API trực tiếp (SRS 2.2)
        [HttpGet]
        public async Task<IActionResult> Avatar(int id)
        {
            var file = await _apiClient.GetFileAsync($"users/{id}/avatar");
            if (file == null)
            {
                // Có ContentType để UseStatusCodePages không dựng trang lỗi HTML thay cho ảnh
                return new ContentResult { StatusCode = StatusCodes.Status404NotFound, Content = string.Empty, ContentType = "text/plain" };
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "private, max-age=60";
            return File(file.Value.Content, file.Value.ContentType);
        }

        // Đổi dữ liệu người dùng từ API sang model của trang hồ sơ
        private static ProfileViewModel ToProfileViewModel(UserDTO user)
        {
            return new ProfileViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber,
                Position = user.Position,
                Email = user.Email,
                DepartmentName = user.DepartmentName,
                RoleName = MenuBuilder.RoleDisplayName(user.Role ?? string.Empty),
                HasAvatar = user.HasAvatar
            };
        }

        // Admin vào thẳng khu quản trị riêng; các vai trò khác vào trang chủ người dùng
        private IActionResult RedirectAfterLogin(string? returnUrl, bool isAdmin)
        {
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : isAdmin ? RedirectToAction("Index", "Home", new { area = "Admin" }) : RedirectToAction("Index", "Home");
        }

        // UC-01 luồng 3a, 4a, 4b: các lỗi đăng nhập hiển thị ngay trên form
        private static bool TryGetLoginError(ApiException exception, out string message)
        {
            switch (exception.Code)
            {
                case ErrorCodes.RateLimited:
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
