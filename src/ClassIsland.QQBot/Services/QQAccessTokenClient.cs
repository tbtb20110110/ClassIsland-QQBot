using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ClassIsland.QQBot.Models;

namespace ClassIsland.QQBot.Services;

public sealed class QQAccessTokenClient(HttpClient httpClient)
{
    private const string TokenEndpoint = "https://bots.qq.com/app/getAppAccessToken";
    private static readonly TimeSpan MinimumCacheLifetime = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string? _cachedAppId;
    private string? _cachedSecret;
    private string? _cachedAccessToken;
    private DateTimeOffset _refreshAt;

    public async Task<string> GetAccessTokenAsync(
        QQBotCredentials credentials,
        CancellationToken cancellationToken)
    {
        if (!credentials.IsValid)
            throw new ArgumentException("QQ Bot AppID and AppSecret are required.", nameof(credentials));

        if (IsCacheValid(credentials))
            return _cachedAccessToken!;

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            // Another caller may have refreshed the token while this caller waited.
            if (IsCacheValid(credentials))
                return _cachedAccessToken!;

            using var response = await httpClient.PostAsJsonAsync(
                TokenEndpoint,
                new TokenRequest(credentials.AppId, credentials.AppSecret),
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"QQ Bot token request failed with HTTP {(int)response.StatusCode}: {body}",
                    null,
                    response.StatusCode);
            }

            var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(
                cancellationToken: cancellationToken);

            if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken))
                throw new InvalidOperationException("QQ Bot token endpoint returned an empty access_token.");

            _cachedAppId = credentials.AppId;
            _cachedSecret = credentials.AppSecret;
            _cachedAccessToken = payload.AccessToken;

            // QQ returns expires_in as a string containing seconds. If it is missing
            // or malformed, do not cache: the next call will safely obtain a fresh token.
            if (int.TryParse(payload.ExpiresIn, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                && seconds > 0)
            {
                var lifetime = TimeSpan.FromSeconds(seconds);
                var refreshMargin = TimeSpan.FromSeconds(Math.Min(300, Math.Max(30, seconds / 10)));
                if (lifetime - refreshMargin < MinimumCacheLifetime)
                    refreshMargin = TimeSpan.FromTicks(lifetime.Ticks / 5);

                _refreshAt = DateTimeOffset.UtcNow + lifetime - refreshMargin;
            }
            else
            {
                _refreshAt = DateTimeOffset.UtcNow;
            }

            return payload.AccessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private bool IsCacheValid(QQBotCredentials credentials) =>
        string.Equals(_cachedAppId, credentials.AppId, StringComparison.Ordinal)
        && string.Equals(_cachedSecret, credentials.AppSecret, StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(_cachedAccessToken)
        && DateTimeOffset.UtcNow < _refreshAt;

    private sealed record TokenRequest(
        [property: JsonPropertyName("appId")] string AppId,
        [property: JsonPropertyName("clientSecret")] string ClientSecret);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] string? ExpiresIn);
}
