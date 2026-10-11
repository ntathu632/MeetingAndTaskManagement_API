using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class DepartmentService : IDepartmentService
    {
        private const string EntityType = "Department";

        private readonly IDepartmentRepository _departmentRepository;
        private readonly IActivityLogService _activityLogService;

        public DepartmentService(IDepartmentRepository departmentRepository, IActivityLogService activityLogService)
        {
            _departmentRepository = departmentRepository;
            _activityLogService = activityLogService;
        }

        // BR-USR-03: quản lý P khi là trưởng phòng của P hoặc của một phòng ban tổ tiên của P
        public async Task<List<int>> GetManagedDepartmentIdsAsync(int userId)
        {
            var departments = await _departmentRepository.GetAllAsync();
            var childrenByParent = departments.ToLookup(d => d.ParentId);

            var managedIds = new HashSet<int>();
            var pending = new Queue<int>(departments.Where(d => d.ManagerId == userId).Select(d => d.Id));
            while (pending.Count > 0)
            {
                var departmentId = pending.Dequeue();
                if (!managedIds.Add(departmentId))
                {
                    continue;
                }
                foreach (var child in childrenByParent[departmentId])
                {
                    pending.Enqueue(child.Id);
                }
            }

            return managedIds.OrderBy(id => id).ToList();
        }

        // FR-USR-11: cây đủ mọi cấp; phòng ban đã xóa mềm bị bộ lọc của DbContext loại sẵn
        public async Task<List<DepartmentTreeNodeDTO>> GetTreeAsync()
        {
            var departments = await _departmentRepository.GetAllWithManagersAsync();
            var nodes = departments.ToDictionary(d => d.Id, d => new DepartmentTreeNodeDTO
            {
                Id = d.Id,
                Code = d.Code,
                Name = d.Name,
                ManagerId = d.ManagerId,
                ManagerName = d.Manager?.FullName
            });

            var roots = new List<DepartmentTreeNodeDTO>();
            foreach (var department in departments)
            {
                if (department.ParentId is int parentId && nodes.TryGetValue(parentId, out var parent))
                {
                    parent.Children.Add(nodes[department.Id]);
                }
                else
                {
                    roots.Add(nodes[department.Id]);
                }
            }

            SortByName(roots);
            return roots;
        }

        public async Task<DepartmentDTO> GetAsync(int id)
        {
            var department = await _departmentRepository.GetByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);

            return new DepartmentDTO
            {
                Id = department.Id,
                Code = department.Code,
                Name = department.Name,
                Description = department.Description,
                ParentId = department.ParentId,
                ParentName = department.Parent?.Name,
                ManagerId = department.ManagerId,
                ManagerName = department.Manager?.FullName
            };
        }

        // Admin thấy cả người đã vô hiệu; Member/Manager chỉ thấy người đang hoạt động (SRS 3A)
        public async Task<List<DepartmentMemberDTO>> GetMembersAsync(int id, bool isAdmin)
        {
            if (await _departmentRepository.GetByIdAsync(id) == null)
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var members = await _departmentRepository.GetMembersAsync(id, includeInactive: isAdmin);
            return members.Select(ToMemberDTO).ToList();
        }

        // FR-USR-09
        public async Task<DepartmentDTO> CreateAsync(SaveDepartmentRequestDTO request)
        {
            await ValidateAsync(request, departmentId: null);

            var department = new Department
            {
                Code = request.Code,
                Name = request.Name,
                Description = request.Description,
                ParentId = request.ParentId,
                ManagerId = request.ManagerId
            };
            _departmentRepository.Add(department);
            await _departmentRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.DepartmentCreated, EntityType, department.Id, $"Tạo phòng ban \"{department.Name}\"");

            return await GetAsync(department.Id);
        }

        // FR-USR-09
        public async Task<DepartmentDTO> UpdateAsync(int id, SaveDepartmentRequestDTO request)
        {
            var department = await _departmentRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);
            await ValidateAsync(request, departmentId: id);

            department.Code = request.Code;
            department.Name = request.Name;
            department.Description = request.Description;
            department.ParentId = request.ParentId;
            department.ManagerId = request.ManagerId;
            await _departmentRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.DepartmentUpdated, EntityType, id, $"Sửa phòng ban \"{department.Name}\"");

            return await GetAsync(id);
        }

        // FR-USR-10, BR-USR-04: xóa mềm, chỉ khi không còn phòng ban con và thành viên đang hoạt động
        public async Task DeleteAsync(int id)
        {
            var department = await _departmentRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);

            if (await _departmentRepository.HasChildrenAsync(id) || await _departmentRepository.HasActiveMembersAsync(id))
            {
                throw new AppException(ErrorCodes.DepartmentNotEmpty);
            }

            department.IsDeleted = true;
            await _departmentRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.DepartmentDeleted, EntityType, id, $"Xóa phòng ban \"{department.Name}\"");
        }

        // BR-USR-01, BR-USR-02. departmentId = null khi tạo mới
        private async Task ValidateAsync(SaveDepartmentRequestDTO request, int? departmentId)
        {
            if (await _departmentRepository.CodeExistsAsync(request.Code, departmentId))
            {
                throw new AppException(ErrorCodes.DepartmentCodeExists);
            }

            if (request.ParentId is int parentId)
            {
                var departments = await _departmentRepository.GetAllAsync();
                var parentExists = departments.Any(d => d.Id == parentId);
                // Không được chọn chính nó hoặc phòng ban con cháu của nó làm phòng ban cha
                var isSelfOrDescendant = departmentId is int id
                    && (parentId == id || GetDescendantIds(departments, id).Contains(parentId));
                if (!parentExists || isSelfOrDescendant)
                {
                    throw new AppException(ErrorCodes.InvalidParentDepartment);
                }
            }

            if (request.ManagerId is int managerId)
            {
                var manager = await _departmentRepository.GetUserAsync(managerId)
                    ?? throw new AppException(ErrorCodes.ValidationError, "Trưởng phòng không tồn tại");
                if (!manager.IsActive)
                {
                    throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?>
                    {
                        ["userIds"] = new[] { managerId }
                    });
                }
            }
        }

        private static HashSet<int> GetDescendantIds(List<Department> departments, int departmentId)
        {
            var childrenByParent = departments.ToLookup(d => d.ParentId);
            var descendants = new HashSet<int>();
            var pending = new Queue<int>(childrenByParent[departmentId].Select(d => d.Id));
            while (pending.Count > 0)
            {
                var id = pending.Dequeue();
                if (descendants.Add(id))
                {
                    foreach (var child in childrenByParent[id])
                    {
                        pending.Enqueue(child.Id);
                    }
                }
            }
            return descendants;
        }

        private static DepartmentMemberDTO ToMemberDTO(AppUser user)
        {
            return new DepartmentMemberDTO
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                Position = user.Position,
                DepartmentId = user.DepartmentId,
                HasAvatar = !string.IsNullOrEmpty(user.AvatarPath),
                IsActive = user.IsActive
            };
        }

        private static void SortByName(List<DepartmentTreeNodeDTO> nodes)
        {
            nodes.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            foreach (var node in nodes)
            {
                SortByName(node.Children);
            }
        }
    }
}
