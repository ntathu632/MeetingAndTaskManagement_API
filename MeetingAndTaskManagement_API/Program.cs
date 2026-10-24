using Microsoft.AspNetCore.DataProtection;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using MeetingAndTaskManagement_API.CustomActionFilter;
using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Data.Seed;
using MeetingAndTaskManagement_API.Middlewares;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Options;
using MeetingAndTaskManagement_API.Repositories.Attachments;
using MeetingAndTaskManagement_API.BackgroundServices;
using MeetingAndTaskManagement_API.Repositories.Calendar;
using MeetingAndTaskManagement_API.Repositories.Reports;
using MeetingAndTaskManagement_API.Repositories.Minutes;
using MeetingAndTaskManagement_API.Repositories.Auth;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Repositories.Labels;
using MeetingAndTaskManagement_API.Repositories.Projects;
using MeetingAndTaskManagement_API.Repositories.Rooms;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_API.Services.Attachments;
using MeetingAndTaskManagement_API.Services.Calendar;
using MeetingAndTaskManagement_API.Services.Reports;
using MeetingAndTaskManagement_API.Services.Minutes;
using MeetingAndTaskManagement_API.Services.Auth;
using MeetingAndTaskManagement_API.Services.Email;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_API.Services.Labels;
using MeetingAndTaskManagement_API.Services.Projects;
using MeetingAndTaskManagement_API.Repositories.Tasks;
using MeetingAndTaskManagement_API.Services.Tasks;
using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_API.Repositories.System;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_API.Services.Rooms;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

const string TokenRevokedItemKey = "TokenRevoked";

var builder = WebApplication.CreateBuilder(args);
builder.UseAppSerilog("api");

// Add services to the container.

// Khóa bảo vệ dữ liệu (token đặt lại mật khẩu...) lưu ra tệp để không mất khi ứng dụng khởi động lại trên máy chủ
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));

builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;

        // BR-AUTH-02: 5 lần sai liên tiếp thì khóa 15 phút
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<AppRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    // Cần cho token đặt lại mật khẩu (FR-AUTH-04)
    .AddDefaultTokenProviders();

// FR-AUTH-04: liên kết đặt lại mật khẩu hết hạn sau 30 phút; đổi mật khẩu làm security stamp đổi nên token chỉ dùng được một lần
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromMinutes(AuthService.ResetTokenLifetimeMinutes));

// BR-AUTH-01: bỏ bộ kiểm tra mặc định (quy tắc thành phần, thông điệp tiếng Anh), chỉ dùng PasswordPolicyValidator
builder.Services.RemoveAll<IPasswordValidator<AppUser>>();
builder.Services.AddScoped<IPasswordValidator<AppUser>, PasswordPolicyValidator>();
builder.Services.AddSingleton<ICommonPasswordList, CommonPasswordList>();

builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;

        // Giữ nguyên tên claim theo BR-AUTH-03 (sub, email, name, role, stamp)
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = AppClaimTypes.Role,
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            // FR-AUTH-09, BR-AUTH-04: stamp trong token khác stamp hiện tại thì token đã bị thu hồi
            OnTokenValidated = async context =>
            {
                var userIdValue = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                var tokenStamp = context.Principal?.FindFirst(AppClaimTypes.SecurityStamp)?.Value;
                var stateService = context.HttpContext.RequestServices.GetRequiredService<IUserAuthStateService>();
                var state = int.TryParse(userIdValue, out var userId) ? await stateService.GetAsync(userId) : null;

                if (state == null || state.SecurityStamp != tokenStamp)
                {
                    context.HttpContext.Items[TokenRevokedItemKey] = true;
                    context.Fail(ErrorCodes.TokenRevoked);
                }
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                var code = context.HttpContext.Items.ContainsKey(TokenRevokedItemKey)
                    ? ErrorCodes.TokenRevoked
                    : ErrorCodes.Unauthorized;
                await AppProblemDetails.WriteAsync(context.HttpContext, code);
            },
            OnForbidden = context => AppProblemDetails.WriteAsync(context.HttpContext, ErrorCodes.Forbidden)
        };
    });

builder.Services.AddMemoryCache();

builder.Services.AddScoped<IRefreshTokenRepository, SQLRefreshTokenRepository>();
builder.Services.AddScoped<IDepartmentRepository, SQLDepartmentRepository>();
builder.Services.AddScoped<IUserRepository, SQLUserRepository>();
builder.Services.AddScoped<IEquipmentRepository, SQLEquipmentRepository>();
builder.Services.AddScoped<ILabelRepository, SQLLabelRepository>();
builder.Services.AddScoped<IRoomRepository, SQLRoomRepository>();
builder.Services.AddScoped<IMeetingRepository, SQLMeetingRepository>();
builder.Services.AddScoped<IProjectRepository, SQLProjectRepository>();

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IUserAuthStateService, UserAuthStateService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUserAccountService, UserAccountService>();
builder.Services.AddScoped<IUserTransferRepository, SQLUserTransferRepository>();
builder.Services.AddScoped<IUserTransferService, UserTransferService>();
builder.Services.AddScoped<IUserImportService, UserImportService>();
builder.Services.AddScoped<IUserExportService, UserExportService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IEquipmentService, EquipmentService>();
builder.Services.AddScoped<ILabelService, LabelService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IMeetingService, MeetingService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<ITaskRepository, SQLTaskRepository>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IActivityLogRepository, SQLActivityLogRepository>();
builder.Services.AddScoped<ISystemSettingRepository, SQLSystemSettingRepository>();
builder.Services.AddScoped<ISystemSettingsService, SystemSettingsService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<INotificationRepository, SQLNotificationRepository>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IEmailOutboxRepository, SQLEmailOutboxRepository>();
builder.Services.AddScoped<IReminderRepository, SQLReminderRepository>();
builder.Services.AddScoped<ICleanupRepository, SQLCleanupRepository>();
builder.Services.AddScoped<IEmailOutboxProcessor, EmailOutboxProcessor>();
builder.Services.AddScoped<IReminderService, ReminderService>();
builder.Services.AddScoped<ICleanupService, CleanupService>();
// Tác vụ nền (SRS 2.2): chạy trong tiến trình API, giả định đúng 1 instance (A7)
builder.Services.AddHostedService<ReminderWorker>();
builder.Services.AddHostedService<RoomHoldWorker>();
builder.Services.AddHostedService<MeetingNoShowWorker>();
builder.Services.AddHostedService<EmailOutboxWorker>();
builder.Services.AddHostedService<CleanupWorker>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IAvatarStorage, LocalAvatarStorage>();
builder.Services.AddSingleton<IAttachmentStorage, LocalAttachmentStorage>();
builder.Services.AddScoped<IAttachmentRepository, SQLAttachmentRepository>();
builder.Services.AddScoped<IAttachmentService, AttachmentService>();
builder.Services.AddScoped<IAttachmentTarget, MeetingAttachmentTarget>();
builder.Services.AddScoped<IAttachmentTarget, TaskAttachmentTarget>();
builder.Services.AddScoped<IReportRepository, SQLReportRepository>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<ICalendarRepository, SQLCalendarRepository>();
builder.Services.AddScoped<ICalendarService, CalendarService>();
builder.Services.AddScoped<MeetingAndTaskManagement_API.Repositories.Dashboard.IDashboardRepository, MeetingAndTaskManagement_API.Repositories.Dashboard.SQLDashboardRepository>();
builder.Services.AddScoped<MeetingAndTaskManagement_API.Services.Dashboard.IDashboardService, MeetingAndTaskManagement_API.Services.Dashboard.DashboardService>();
builder.Services.AddScoped<MeetingAndTaskManagement_API.Repositories.Dashboard.ITaskDashboardRepository, MeetingAndTaskManagement_API.Repositories.Dashboard.SQLTaskDashboardRepository>();
builder.Services.AddScoped<MeetingAndTaskManagement_API.Services.Dashboard.ITaskDashboardService, MeetingAndTaskManagement_API.Services.Dashboard.TaskDashboardService>();
builder.Services.AddScoped<MeetingAndTaskManagement_API.Repositories.Availability.IAvailabilityRepository, MeetingAndTaskManagement_API.Repositories.Availability.SQLAvailabilityRepository>();
builder.Services.AddScoped<MeetingAndTaskManagement_API.Services.Availability.IAvailabilityService, MeetingAndTaskManagement_API.Services.Availability.AvailabilityService>();
builder.Services.AddScoped<IMinutesRepository, SQLMinutesRepository>();
builder.Services.AddScoped<IMinutesHtmlSanitizer, MinutesHtmlSanitizer>();
builder.Services.AddScoped<IMinutesService, MinutesService>();
builder.Services.AddScoped<IMinutesPdfService, MinutesPdfService>();
builder.Services.AddScoped<IMeetingTaskRepository, SQLMeetingTaskRepository>();
builder.Services.AddScoped<ILinkableTaskReader, TaskServiceLinkableTaskReader>();
builder.Services.AddScoped<IMeetingTaskService, MeetingTaskService>();
builder.Services.AddScoped<ISessionRevocationService, SessionRevocationService>();

// SMTP không bắt buộc khi khởi động: thiếu secrets thì chỉ bỏ qua việc gửi email
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<IEmailQueue, EmailQueue>();
builder.Services.Configure<WebOptions>(builder.Configuration.GetSection(WebOptions.SectionName));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();

builder.Services.AddControllers(options => options.Filters.Add<PasswordChangeRequiredFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = AppProblemDetails.CreateValidationResponse);
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, new OpenApiSecurityScheme
    {
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = JwtBearerDefaults.AuthenticationScheme,
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = JwtBearerDefaults.AuthenticationScheme
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddAppRateLimiting();

var app = builder.Build();

await DbInitializer.InitializeAsync(app.Services);

// Configure the HTTP request pipeline.
// NFR-LOG-01: đặt trước bộ xử lý lỗi để log ghi đúng mã trạng thái cuối cùng (401, 404... chứ không phải 500)
app.UseAppRequestLogging();
app.UseExceptionHandler();

// Bật Swagger cả khi triển khai (host) để xem và thử API trực tiếp
app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

// NFR-SEC-02: header bảo mật cơ bản cho mọi phản hồi
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// Kiểm tra ứng dụng còn sống (không truy vấn CSDL), dùng khi triển khai
app.MapGet("/health", () => Results.Text("Healthy")).AllowAnonymous();

app.MapControllers();

app.Run();
