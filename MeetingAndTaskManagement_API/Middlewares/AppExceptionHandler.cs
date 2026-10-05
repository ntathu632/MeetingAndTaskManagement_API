using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Diagnostics;

namespace MeetingAndTaskManagement_API.Middlewares
{
    public class AppExceptionHandler : IExceptionHandler
    {
        private readonly IProblemDetailsService _problemDetailsService;
        private readonly ILogger<AppExceptionHandler> _logger;

        public AppExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<AppExceptionHandler> logger)
        {
            _problemDetailsService = problemDetailsService;
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var problem = exception is AppException appException
                ? AppProblemDetails.Create(httpContext, appException)
                : AppProblemDetails.Create(httpContext, ErrorCodes.InternalError);

            if (exception is not AppException)
            {
                // SRS 8.1: lỗi 500 không trả chi tiết kỹ thuật, chỉ ghi log kèm traceId
                _logger.LogError(exception, "Lỗi không mong đợi, traceId {TraceId}", problem.Extensions["traceId"]);
            }

            httpContext.Response.StatusCode = problem.Status!.Value;
            return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem,
                Exception = exception
            });
        }
    }
}
