using System.Threading.RateLimiting;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.RateLimiting;

namespace MeetingAndTaskManagement_API.Middlewares
{
    public static class RateLimitPolicies
    {
        public const string Login = "login";
        public const string ForgotPassword = "forgot-password";
    }

    // NFR-SEC-06: đăng nhập 10 lần/phút/IP, quên mật khẩu 3 lần/15 phút/IP, endpoint khác 300 lần/phút/người dùng (chưa đăng nhập tính theo IP)
    public static class RateLimitingSetup
    {
        public static IServiceCollection AddAppRateLimiting(this IServiceCollection services)
        {
            services.AddRateLimiter(options =>
            {
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                    }
                    await AppProblemDetails.WriteAsync(context.HttpContext, ErrorCodes.RateLimited);
                };

                options.AddPolicy(RateLimitPolicies.Login, context => RateLimitPartition.GetFixedWindowLimiter(
                    "login:" + GetIp(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
                options.AddPolicy(RateLimitPolicies.ForgotPassword, context => RateLimitPartition.GetFixedWindowLimiter(
                    "forgot:" + GetIp(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(15) }));

                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var userId = context.User.FindFirst("sub")?.Value;
                    var key = userId != null ? "user:" + userId : "ip:" + GetIp(context);
                    return RateLimitPartition.GetFixedWindowLimiter(key,
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) });
                });
            });
            return services;
        }

        private static string GetIp(HttpContext context)
        {
            return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }
    }
}
