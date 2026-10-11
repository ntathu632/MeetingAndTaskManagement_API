using Ganss.Xss;

namespace MeetingAndTaskManagement_API.Services.Minutes
{
    // Chỉ giữ các thẻ của BR-MIN-04: p, br, strong, em, u, s, ul, ol, li, h3, h4, blockquote, a (href http/https), table, thead, tbody, tr, th, td.
    // Mọi thuộc tính khác (style, class, sự kiện on...) bị bỏ
    public class MinutesHtmlSanitizer : IMinutesHtmlSanitizer
    {
        private static readonly string[] AllowedTags =
        {
            "p", "br", "strong", "em", "u", "s", "ul", "ol", "li", "h3", "h4", "blockquote", "a", "table", "thead", "tbody", "tr", "th", "td"
        };

        private readonly HtmlSanitizer _sanitizer;

        public MinutesHtmlSanitizer()
        {
            _sanitizer = new HtmlSanitizer();
            _sanitizer.AllowedTags.Clear();
            foreach (var tag in AllowedTags)
            {
                _sanitizer.AllowedTags.Add(tag);
            }
            _sanitizer.AllowedAttributes.Clear();
            _sanitizer.AllowedAttributes.Add("href");
            _sanitizer.AllowedSchemes.Clear();
            _sanitizer.AllowedSchemes.Add("http");
            _sanitizer.AllowedSchemes.Add("https");
            _sanitizer.AllowedCssProperties.Clear();
            _sanitizer.AllowedClasses.Clear();
            _sanitizer.AllowDataAttributes = false;

            // Liên kết trong biên bản mở ở thẻ mới và không lộ trang gốc
            _sanitizer.PostProcessNode += (_, e) =>
            {
                if (e.Node is AngleSharp.Html.Dom.IHtmlAnchorElement anchor)
                {
                    anchor.SetAttribute("target", "_blank");
                    anchor.SetAttribute("rel", "noopener noreferrer");
                }
            };
        }

        public string Sanitize(string html)
        {
            // HtmlSanitizer không an toàn khi dùng chung giữa nhiều luồng nếu cấu hình bị đổi; ở đây cấu hình cố định sau khi khởi tạo
            return _sanitizer.Sanitize(html).Trim();
        }
    }
}
