namespace MeetingAndTaskManagement_Web.Navigation
{
    public record MenuItem(string Label, string Controller, string Action, string? Area = null);

    // Title rỗng thì nhóm không có tiêu đề (nhóm menu chính)
    public record MenuGroup(string? Title, IReadOnlyList<MenuItem> Items);
}
