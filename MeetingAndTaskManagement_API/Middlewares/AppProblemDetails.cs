using System.Diagnostics;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Middlewares
{
    // SRS 8.1: mọi lỗi trả về theo Problem Details (RFC 9457) kèm code và traceId
    public static class AppProblemDetails
    {
        private const string ContentType = "application/problem+json";
        private const string TypeBaseUrl = "https://mtms.local/problems/";

        public static ProblemDetails Create(HttpContext httpContext, string code, string? detail = null)
        {
            var (statusCode, title) = ErrorDefinitions.Get(code);
            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail
            };
            Fill(problem, httpContext, code);
            return problem;
        }

        public static ProblemDetails Create(HttpContext httpContext, AppException exception)
        {
            var problem = new ProblemDetails
            {
                Status = exception.StatusCode,
                Title = exception.Title,
                Detail = exception.Detail
            };
            foreach (var extension in exception.Extensions)
            {
                problem.Extensions[extension.Key] = extension.Value;
            }
            Fill(problem, httpContext, exception.Code);
            return problem;
        }

        // Dùng cho các chỗ ngoài controller như sự kiện của JwtBearer
        public static async Task WriteAsync(HttpContext httpContext, string code, string? detail = null)
        {
            var problem = Create(httpContext, code, detail);
            httpContext.Response.StatusCode = problem.Status!.Value;
            var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
            await problemDetailsService.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem
            });
        }

        public static IActionResult CreateValidationResponse(ActionContext context)
        {
            var errors = context.ModelState
                .Where(entry => entry.Value is { Errors.Count: > 0 })
                .ToDictionary(
                    entry => ToCamelCase(entry.Key),
                    entry => entry.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

            var (statusCode, title) = ErrorDefinitions.Get(ErrorCodes.ValidationError);
            var problem = new ValidationProblemDetails(errors)
            {
                Status = statusCode,
                Title = title,
                Detail = $"Có {errors.Count} trường không hợp lệ"
            };
            Fill(problem, context.HttpContext, ErrorCodes.ValidationError);

            return new ObjectResult(problem)
            {
                StatusCode = statusCode,
                ContentTypes = { ContentType }
            };
        }

        private static void Fill(ProblemDetails problem, HttpContext httpContext, string code)
        {
            problem.Type = TypeBaseUrl + code.ToLowerInvariant().Replace('_', '-');
            problem.Instance = httpContext.Request.Path;
            problem.Extensions["code"] = code;
            problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        }

        private static string ToCamelCase(string key)
        {
            return string.IsNullOrEmpty(key) ? key : char.ToLowerInvariant(key[0]) + key[1..];
        }
    }
}
