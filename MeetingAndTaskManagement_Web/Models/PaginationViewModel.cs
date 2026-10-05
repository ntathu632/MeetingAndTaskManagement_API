namespace MeetingAndTaskManagement_Web.Models;

// Dữ liệu cho partial _Pagination: urlForPage tạo đường dẫn tới một trang và giữ nguyên các bộ lọc hiện có
public class PaginationViewModel
{
    private readonly Func<int, string> _urlForPage;

    public PaginationViewModel(int page, int totalPages, int totalItems, Func<int, string> urlForPage)
    {
        Page = page;
        TotalPages = totalPages;
        TotalItems = totalItems;
        _urlForPage = urlForPage;
    }

    public int Page { get; }
    public int TotalPages { get; }
    public int TotalItems { get; }

    public string UrlForPage(int page) => _urlForPage(page);
}
