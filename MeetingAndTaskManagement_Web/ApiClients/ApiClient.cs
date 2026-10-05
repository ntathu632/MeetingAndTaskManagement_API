using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // Typed HttpClient gọi MeetingAndTaskManagement_API; token do ApiTokenHandler gắn
    public class ApiClient
    {
        private readonly HttpClient _httpClient;

        public ApiClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<T> GetAsync<T>(string url)
        {
            using var response = await _httpClient.GetAsync(url);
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
            using var response = await _httpClient.PostAsJsonAsync(url, body);
            return await ReadAsync<T>(response);
        }

        public async Task PostAsync(string url, object? body = null)
        {
            using var response = await _httpClient.PostAsJsonAsync(url, body);
            await EnsureSuccessAsync(response);
        }

        private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        {
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<T>()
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
                problem = await response.Content.ReadFromJsonAsync<ApiProblem>();
            }

            throw new ApiException(problem ?? new ApiProblem
            {
                Status = (int)response.StatusCode,
                Title = response.ReasonPhrase ?? "Lỗi không xác định"
            });
        }
    }
}
