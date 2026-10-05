using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using Microsoft.Extensions.Caching.Memory;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // SRS 2.2: tự gắn access token; gặp 401 thì refresh một lần rồi gửi lại request
    public class ApiTokenHandler : DelegatingHandler
    {
        public const string RefreshClientName = "ApiRefresh";

        // Kết quả refresh được dùng lại cho các request song song cùng refresh token, trong thời gian ân hạn của API (BR-AUTH-03)
        private static readonly TimeSpan RefreshResultCacheDuration = TimeSpan.FromSeconds(25);
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> RefreshLocks = new();

        private readonly IAuthCookieService _authCookieService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        public ApiTokenHandler(IAuthCookieService authCookieService, IHttpClientFactory httpClientFactory, IMemoryCache cache)
        {
            _authCookieService = authCookieService;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var accessToken = await _authCookieService.GetAccessTokenAsync();
            if (string.IsNullOrEmpty(accessToken))
            {
                return await base.SendAsync(request, cancellationToken);
            }

            var retryRequest = await CloneAsync(request);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                return response;
            }

            var tokens = await RefreshAsync(cancellationToken);
            if (tokens == null)
            {
                await _authCookieService.SignOutAsync();
                return response;
            }

            response.Dispose();
            retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
            return await base.SendAsync(retryRequest, cancellationToken);
        }

        private async Task<AuthTokenDTO?> RefreshAsync(CancellationToken cancellationToken)
        {
            var refreshToken = await _authCookieService.GetRefreshTokenAsync();
            if (string.IsNullOrEmpty(refreshToken))
            {
                return null;
            }

            // Trong một phiên chỉ một lần refresh chạy tại một thời điểm, các request khác chờ và dùng token mới
            var refreshLock = RefreshLocks.GetOrAdd(refreshToken, _ => new SemaphoreSlim(1, 1));
            await refreshLock.WaitAsync(cancellationToken);
            try
            {
                if (!_cache.TryGetValue(refreshToken, out AuthTokenDTO? tokens))
                {
                    var client = _httpClientFactory.CreateClient(RefreshClientName);
                    using var response = await client.PostAsJsonAsync(
                        "auth/refresh",
                        new RefreshTokenRequestDTO { RefreshToken = refreshToken },
                        cancellationToken);
                    if (!response.IsSuccessStatusCode)
                    {
                        return null;
                    }

                    tokens = await response.Content.ReadFromJsonAsync<AuthTokenDTO>(cancellationToken);
                    _cache.Set(refreshToken, tokens, RefreshResultCacheDuration);
                }

                if (tokens != null)
                {
                    await _authCookieService.UpdateTokensAsync(tokens);
                }
                return tokens;
            }
            finally
            {
                refreshLock.Release();
                RefreshLocks.TryRemove(refreshToken, out _);
            }
        }

        // Nội dung request chỉ đọc được một lần nên phải sao chép trước khi gửi để có thể gửi lại
        private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request)
        {
            var clone = new HttpRequestMessage(request.Method, request.RequestUri) { Version = request.Version };
            foreach (var header in request.Headers)
            {
                clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            if (request.Content != null)
            {
                var content = new ByteArrayContent(await request.Content.ReadAsByteArrayAsync());
                foreach (var header in request.Content.Headers)
                {
                    content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
                clone.Content = content;
            }
            return clone;
        }
    }
}
