using System.Diagnostics;
using Serilog;
using Serilog.Events;

namespace MeetingAndTaskManagement_API.Middlewares
{
    // NFR-LOG-01: Serilog ghi Console và File (cuộn theo ngày, giữ 14 file); mỗi request ghi method, path, status, thời gian, userId, traceId.
    // NFR-SEC-08: chỉ ghi path (không ghi query string, body, header) nên không lộ mật khẩu hay token
    public static class SerilogSetup
    {
        private const string FileTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}";

        public static void UseAppSerilog(this WebApplicationBuilder builder, string filePrefix)
        {
            builder.Host.UseSerilog((context, logger) => logger
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                // Câu lệnh SQL của EF chứa nhiều dữ liệu và làm log rất dài nên chỉ ghi từ mức Warning
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogEventLevel.Fatal)
                // Nhắc việc ghi ReminderLogs và chủ động bắt lỗi trùng khóa (chống nhắc hai lần), EF vẫn tự ghi mức Error cho lỗi đó nên tắt riêng nhóm Update; lỗi thật vẫn lộ qua log request
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Update", LogEventLevel.Fatal)
                // Cảnh báo cấu hình bộ lọc xóa mềm của EF (đã biết, không ảnh hưởng) chỉ lặp lại mỗi lần khởi động
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Model.Validation", LogEventLevel.Error)
                .ReadFrom.Configuration(context.Configuration)
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File($"logs/{filePrefix}-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14, outputTemplate: FileTemplate));
        }

        public static void UseAppRequestLogging(this WebApplication app)
        {
            app.UseSerilogRequestLogging(options =>
            {
                options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0} ms";
                options.GetLevel = (httpContext, _, exception) => exception != null || httpContext.Response.StatusCode >= 500
                    ? LogEventLevel.Error
                    : Path.HasExtension(httpContext.Request.Path.Value) ? LogEventLevel.Verbose : LogEventLevel.Information;
                options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
                {
                    diagnosticContext.Set("UserId", httpContext.User.FindFirst("sub")?.Value ?? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "-");
                    diagnosticContext.Set("TraceId", Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier);
                };
            });
        }
    }
}
