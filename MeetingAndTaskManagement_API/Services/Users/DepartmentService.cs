using MeetingAndTaskManagement_API.Repositories.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class DepartmentService : IDepartmentService
    {
        private readonly IDepartmentRepository _departmentRepository;

        public DepartmentService(IDepartmentRepository departmentRepository)
        {
            _departmentRepository = departmentRepository;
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
    }
}
