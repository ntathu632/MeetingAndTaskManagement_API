using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // Typed HttpClient gọi MeetingAndTaskManagement_API; token do ApiTokenHandler gắn
    public class ApiClient
    {
        // Giống mặc định của HttpClient (camelCase, không phân biệt hoa thường) và thêm enum dạng chuỗi,
        // khớp với cách API ghi enum (SRS 8.3: "status": "Scheduled")
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly HttpClient _httpClient;

        public ApiClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<T> GetAsync<T>(string url, CancellationToken cancellationToken = default)
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);
            return await ReadAsync<T>(response);
        }

        // Dùng ngay sau khi đăng nhập, lúc cookie xác thực chưa được ghi nên handler chưa có token để gắn
        public async Task<T> GetAsync<T>(string url, string accessToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _httpClient.SendAsync(request);
            return await ReadAsync<T>(response);
        }

        public async Task<T> PostAsync<T>(string url, object? body = null)
        {
            using var response = await _httpClient.PostAsJsonAsync(url, body, JsonOptions);
            return await ReadAsync<T>(response);
        }

        public async Task PostAsync(string url, object? body = null)
        {
            using var response = await _httpClient.PostAsJsonAsync(url, body, JsonOptions);
            await EnsureSuccessAsync(response);
        }

        public async Task<T> PutAsync<T>(string url, object? body = null)
        {
            using var response = await _httpClient.PutAsJsonAsync(url, body, JsonOptions);
            return await ReadAsync<T>(response);
        }

        public async Task PutAsync(string url, object? body = null)
        {
            using var response = await _httpClient.PutAsJsonAsync(url, body, JsonOptions);
            await EnsureSuccessAsync(response);
        }

        // Tải tệp nhị phân (ví dụ ảnh đại diện); trả null khi API báo 404
        public async Task<(byte[] Content, string ContentType)?> GetFileAsync(string url)
        {
            using var response = await _httpClient.GetAsync(url);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            await EnsureSuccessAsync(response);
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
            return (await response.Content.ReadAsByteArrayAsync(), contentType);
        }

        // Gửi một tệp dạng multipart. Nội dung được đọc hết vào bộ nhớ (ByteArrayContent) để ApiTokenHandler
        // có thể gửi lại yêu cầu sau khi refresh token; luồng StreamContent chỉ đọc được một lần
        public async Task<T> PutFileAsync<T>(string url, string fieldName, string fileName, string? contentType, byte[] content)
        {
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(content);
            if (!string.IsNullOrEmpty(contentType))
            {
                file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            }
            form.Add(file, fieldName, fileName);

            using var response = await _httpClient.PutAsync(url, form);
            return await ReadAsync<T>(response);
        }

        // Tải lên một tệp kèm các trường văn bản (POST /attachments). Nội dung được đọc hết vào bộ nhớ như PutFileAsync
        public async Task<T> PostFileAsync<T>(string url, IReadOnlyDictionary<string, string> fields, string fieldName, string fileName, string? contentType, byte[] content)
        {
            using var form = new MultipartFormDataContent();
            foreach (var (name, value) in fields)
            {
                form.Add(new StringContent(value), name);
            }
            var file = new ByteArrayContent(content);
            if (!string.IsNullOrEmpty(contentType))
            {
                file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            }
            form.Add(file, fieldName, fileName);

            using var response = await _httpClient.PostAsync(url, form);
            return await ReadAsync<T>(response);
        }

        // Tải tệp kèm tên gốc do API trả trong Content-Disposition
        public async Task<(byte[] Content, string ContentType, string FileName)> DownloadFileAsync(string url)
        {
            using var response = await _httpClient.GetAsync(url);
            await EnsureSuccessAsync(response);
            var disposition = response.Content.Headers.ContentDisposition;
            var fileName = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"') ?? "tai-lieu";
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
            return (await response.Content.ReadAsByteArrayAsync(), contentType, fileName);
        }

        public async Task DeleteAsync(string url)
        {
            using var response = await _httpClient.DeleteAsync(url);
            await EnsureSuccessAsync(response);
        }

        // Đọc kèm ETag của tài nguyên để gửi lại trong If-Match khi sửa (SRS 8.1)
        public async Task<ApiResult<T>> GetWithETagAsync<T>(string url)
        {
            using var response = await _httpClient.GetAsync(url);
            var value = await ReadAsync<T>(response);
            return new ApiResult<T>(value, response.Headers.ETag?.ToString());
        }

        public async Task<T> PostAsync<T>(string url, object? body, string eTag)
        {
            using var response = await SendWithETagAsync(HttpMethod.Post, url, body, eTag);
            return await ReadAsync<T>(response);
        }

        public async Task<T> PutAsync<T>(string url, object? body, string eTag)
        {
            using var response = await SendWithETagAsync(HttpMethod.Put, url, body, eTag);
            return await ReadAsync<T>(response);
        }

        public async Task<T> PatchAsync<T>(string url, object? body, string eTag)
        {
            using var response = await SendWithETagAsync(HttpMethod.Patch, url, body, eTag);
            return await ReadAsync<T>(response);
        }

        // Như PatchAsync nhưng trả kèm ETag mới của tài nguyên; eTag null thì không gửi If-Match
        public async Task<ApiResult<T>> PatchWithETagAsync<T>(string url, object? body, string? eTag)
        {
            using var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body, options: JsonOptions) };
            if (eTag != null)
            {
                request.Headers.TryAddWithoutValidation("If-Match", eTag);
            }
            using var response = await _httpClient.SendAsync(request);
            var value = await ReadAsync<T>(response);
            return new ApiResult<T>(value, response.Headers.ETag?.ToString());
        }

        private Task<HttpResponseMessage> SendWithETagAsync(HttpMethod method, string url, object? body, string eTag)
        {
            var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body, options: JsonOptions) };
            request.Headers.TryAddWithoutValidation("If-Match", eTag);
            return _httpClient.SendAsync(request);
        }

        // Lần lưu đầu của tài nguyên chưa có ETag (biên bản): If-None-Match: * (SRS 8.1, 9.1)
        public async Task<T> PutIfNoneMatchAsync<T>(string url, object? body)
        {
            var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body, options: JsonOptions) };
            request.Headers.TryAddWithoutValidation("If-None-Match", "*");
            using var response = await _httpClient.SendAsync(request);
            return await ReadAsync<T>(response);
        }

        public async Task DeleteAsync(string url, string eTag)
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, url);
            request.Headers.TryAddWithoutValidation("If-Match", eTag);
            using var response = await _httpClient.SendAsync(request);
            await EnsureSuccessAsync(response);
        }

        private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        {
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
                ?? throw new InvalidOperationException($"API trả về dữ liệu rỗng: {response.RequestMessage?.RequestUri}");
        }

        // SRS 9.1: mọi lỗi API được đọc theo Problem Details
        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            ApiProblem? problem = null;
            if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
            {
                problem = await response.Content.ReadFromJsonAsync<ApiProblem>(JsonOptions);
            }

            throw new ApiException(problem ?? new ApiProblem
            {
                Status = (int)response.StatusCode,
                Title = response.ReasonPhrase ?? "Lỗi không xác định"
            });
        }
    }
}
