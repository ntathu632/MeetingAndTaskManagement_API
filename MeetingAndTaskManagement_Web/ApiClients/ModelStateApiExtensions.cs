using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    public static class ModelStateApiExtensions
    {
        // Đưa lỗi API vào ModelState để form hiển thị tại đúng trường (NFR-USA-04).
        // fieldByCode: mã lỗi nghiệp vụ -> tên trường trên form; mã không có trong đó hiện ở phần tóm tắt lỗi đầu form.
        // Trả false khi không phải lỗi mà form xử lý được (401, 403, 5xx...) để nơi gọi ném tiếp cho bộ lọc chung.
        public static bool TryAddApiProblem(
            this ModelStateDictionary modelState,
            ApiException exception,
            IReadOnlyDictionary<string, string>? fieldByCode = null)
        {
            var problem = exception.Problem;

            if (fieldByCode != null && fieldByCode.TryGetValue(problem.Code, out var field))
            {
                modelState.AddModelError(field, problem.Detail ?? problem.Title);
                return true;
            }

            // VALIDATION_ERROR kèm errors theo từng trường (khóa dạng camelCase)
            if (problem.Status == StatusCodes.Status400BadRequest && problem.Errors.Count > 0)
            {
                foreach (var (key, messages) in problem.Errors)
                {
                    var property = string.IsNullOrEmpty(key) ? string.Empty : char.ToUpperInvariant(key[0]) + key[1..];
                    foreach (var message in messages)
                    {
                        modelState.AddModelError(property, message);
                    }
                }
                return true;
            }

            if (problem.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict)
            {
                modelState.AddModelError(string.Empty, problem.Detail ?? problem.Title);
                return true;
            }

            return false;
        }
    }
}
