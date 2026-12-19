using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ClassIsland.QQBot.Models;

namespace ClassIsland.QQBot.Services;

public sealed class QQAccessTokenClient(HttpClient httpClient)
{
    private const string TokenEndpoint = "https://bots.qq.com/app/getAppAccessToken";

    public async Task<string> GetAccessTokenAsync(
        QQBotCredentials credentials,
        CancellationToken cancellationToken)
    {
        if (!credentials.IsValid)
            throw new ArgumentException("QQ Bot AppID and AppSecret are required.", nameof(credentials));

        using var response = await httpClient.PostAsJsonAsync(
            TokenEndpoint,
            new TokenRequest(credentials.AppId, credentials.AppSecret),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(
            cancellationToken: cancellationToken);

        if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken))
            throw new InvalidOperationException("QQ Bot token endpoint returned an empty access_token.");

        return payload.AccessToken;
    }

    private sealed record TokenRequest(
        [property: JsonPropertyName("appId")] string AppId,
        [property: JsonPropertyName("clientSecret")] string ClientSecret);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] string? ExpiresIn);
}
