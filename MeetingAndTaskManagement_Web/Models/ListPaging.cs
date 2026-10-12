using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Models;

// Phân trang trong bộ nhớ cho các danh sách nhỏ mà API trả về đủ (thiết bị, nhãn, phòng ban, dòng báo cáo...).
// Mỗi trang tối đa PageSize dòng; số trang đọc từ query string và các tham số lọc khác được giữ nguyên khi chuyển trang
public static class ListPaging
{
    public const int PageSize = 10;

    public static (List<T> Items, PaginationViewModel Pagination) Slice<T>(IReadOnlyList<T> all, HttpRequest request, string pageParam = "page")
    {
        var totalPages = Math.Max(1, (int)Math.Ceiling(all.Count / (double)PageSize));
        var requested = int.TryParse(request.Query[pageParam], out var value) ? value : 1;
        var page = Math.Clamp(requested, 1, totalPages);
        var items = all.Skip((page - 1) * PageSize).Take(PageSize).ToList();
        return (items, new PaginationViewModel(page, totalPages, all.Count, target => UrlForPage(request, pageParam, target)));
    }

    private static string UrlForPage(HttpRequest request, string pageParam, int page)
    {
        var query = request.Query
            .Where(pair => !string.Equals(pair.Key, pageParam, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => pair.Key, pair => (string?)pair.Value.ToString());
        query[pageParam] = page.ToString();
        return QueryHelpers.AddQueryString(request.PathBase + request.Path, query);
    }
}
