using System.ComponentModel.DataAnnotations;
using ClosedXML.Excel;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Identity;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class UserImportService : IUserImportService
    {
        // Cột theo thứ tự: Họ tên, Email, SĐT, Chức danh, Mã phòng ban, Vai trò (dòng 1 là tiêu đề)
        private const int NameColumn = 1, EmailColumn = 2, PhoneColumn = 3, PositionColumn = 4, DepartmentColumn = 5, RoleColumn = 6;
        private static readonly byte[] ZipSignature = { 0x50, 0x4B, 0x03, 0x04 };

        private readonly IUserAccountService _userAccountService;
        private readonly IDepartmentRepository _departmentRepository;
        private readonly UserManager<AppUser> _userManager;

        public UserImportService(IUserAccountService userAccountService, IDepartmentRepository departmentRepository, UserManager<AppUser> userManager)
        {
            _userAccountService = userAccountService;
            _departmentRepository = departmentRepository;
            _userManager = userManager;
        }

        // FR-USR-08: xem trước, kiểm tra từng dòng (mã phòng ban, vai trò, định dạng, email trùng trong tệp hoặc đã có trong hệ thống)
        public async Task<UserImportPreviewDTO> PreviewAsync(Stream content, string fileName, long length)
        {
            var rows = await ReadFileAsync(content, fileName, length);
            var departments = (await _departmentRepository.GetAllAsync())
                .ToDictionary(d => d.Code, d => d, StringComparer.OrdinalIgnoreCase);

            var preview = new UserImportPreviewDTO();
            var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                var request = new CreateUserRequestDTO
                {
                    FullName = row.Name,
                    Email = row.Email,
                    PhoneNumber = row.Phone,
                    Position = row.Position,
                    Role = row.Role
                };
                var item = new UserImportPreviewRowDTO
                {
                    Row = row.Number,
                    FullName = request.FullName,
                    Email = request.Email,
                    PhoneNumber = request.PhoneNumber,
                    Position = request.Position,
                    DepartmentCode = string.IsNullOrWhiteSpace(row.DepartmentCode) ? null : row.DepartmentCode.Trim(),
                    Role = row.Role
                };

                if (item.DepartmentCode != null)
                {
                    if (departments.TryGetValue(item.DepartmentCode, out var department))
                    {
                        request.DepartmentId = department.Id;
                        item.DepartmentName = department.Name;
                    }
                    else
                    {
                        item.Error = $"Mã phòng ban \"{row.DepartmentCode}\" không tồn tại";
                    }
                }

                if (item.Error == null)
                {
                    item.Error = Validate(request);
                    item.Role = request.Role;
                }
                if (item.Error == null && !seenEmails.Add(request.Email))
                {
                    item.Error = "Email trùng với một dòng phía trên trong tệp";
                }
                else if (item.Error == null && await _userManager.FindByEmailAsync(request.Email) != null)
                {
                    item.Error = "Email đã được sử dụng";
                }

                preview.Rows.Add(item);
            }

            return preview;
        }

        // FR-USR-08: chỉ nhận .xlsx tối đa 10 MB (kiểm tra cả phần mở rộng lẫn chữ ký tệp)
        public async Task<UserImportResultDTO> ImportAsync(Stream content, string fileName, long length)
        {
            var rows = await ReadFileAsync(content, fileName, length);
            var departments = (await _departmentRepository.GetAllAsync())
                .ToDictionary(d => d.Code, d => d.Id, StringComparer.OrdinalIgnoreCase);

            var result = new UserImportResultDTO();
            foreach (var row in rows)
            {
                var request = new CreateUserRequestDTO
                {
                    FullName = row.Name,
                    Email = row.Email,
                    PhoneNumber = row.Phone,
                    Position = row.Position,
                    Role = row.Role
                };

                if (!string.IsNullOrWhiteSpace(row.DepartmentCode))
                {
                    if (!departments.TryGetValue(row.DepartmentCode.Trim(), out var departmentId))
                    {
                        result.Failed.Add(new UserImportErrorDTO { Row = row.Number, Email = row.Email, Reason = $"Mã phòng ban \"{row.DepartmentCode}\" không tồn tại" });
                        continue;
                    }
                    request.DepartmentId = departmentId;
                }

                var problems = Validate(request);
                if (problems != null)
                {
                    result.Failed.Add(new UserImportErrorDTO { Row = row.Number, Email = row.Email, Reason = problems });
                    continue;
                }

                try
                {
                    var created = await _userAccountService.CreateAsync(request);
                    result.Created.Add(new UserImportCreatedDTO
                    {
                        Row = row.Number,
                        UserId = created.User.Id,
                        FullName = created.User.FullName,
                        Email = created.User.Email,
                        TemporaryPassword = created.TemporaryPassword,
                        EmailSent = created.EmailSent
                    });
                }
                catch (AppException exception)
                {
                    result.Failed.Add(new UserImportErrorDTO { Row = row.Number, Email = row.Email, Reason = exception.Detail ?? exception.Title });
                }
            }

            return result;
        }

        // Kiểm tra loại tệp, kích thước, chữ ký rồi đọc các dòng dữ liệu
        private static async Task<List<ImportRow>> ReadFileAsync(Stream content, string fileName, long length)
        {
            if (length > UserImportLimits.MaxFileBytes)
            {
                throw new AppException(ErrorCodes.FileTooLarge);
            }
            if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                throw new AppException(ErrorCodes.FileTypeNotAllowed);
            }

            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            if (bytes.Length < ZipSignature.Length || !bytes.AsSpan(0, ZipSignature.Length).SequenceEqual(ZipSignature))
            {
                throw new AppException(ErrorCodes.FileTypeNotAllowed);
            }

            return ReadRows(bytes);
        }

        private static string? Validate(CreateUserRequestDTO request)
        {
            if (!Enum.TryParse<Role>(request.Role, true, out var role) || !Enum.IsDefined(role))
            {
                return "Vai trò phải là Admin, Manager hoặc Member";
            }
            request.Role = role.ToString();

            var errors = new List<ValidationResult>();
            return Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true)
                ? null
                : string.Join("; ", errors.Select(e => e.ErrorMessage));
        }

        private static List<ImportRow> ReadRows(byte[] bytes)
        {
            try
            {
                using var workbook = new XLWorkbook(new MemoryStream(bytes));
                var sheet = workbook.Worksheets.First();
                var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
                if (lastRow - 1 > UserImportLimits.MaxRows)
                {
                    throw new AppException(ErrorCodes.ValidationError, $"Mỗi lần chỉ import tối đa {UserImportLimits.MaxRows} dòng");
                }

                var rows = new List<ImportRow>();
                for (var number = 2; number <= lastRow; number++)
                {
                    var excelRow = sheet.Row(number);
                    if (excelRow.IsEmpty())
                    {
                        continue;
                    }

                    rows.Add(new ImportRow(
                        number,
                        Text(excelRow, NameColumn),
                        Text(excelRow, EmailColumn),
                        Text(excelRow, PhoneColumn),
                        Text(excelRow, PositionColumn),
                        Text(excelRow, DepartmentColumn),
                        Text(excelRow, RoleColumn)));
                }
                return rows;
            }
            catch (AppException)
            {
                throw;
            }
            catch (Exception)
            {
                // Tệp .xlsx hỏng hoặc không đọc được
                throw new AppException(ErrorCodes.ValidationError, "Không đọc được tệp Excel, vui lòng dùng đúng tệp mẫu");
            }
        }

        private static string Text(IXLRow row, int column) => row.Cell(column).GetFormattedString().Trim();

        private record ImportRow(int Number, string Name, string Email, string Phone, string Position, string DepartmentCode, string Role);
    }
}
