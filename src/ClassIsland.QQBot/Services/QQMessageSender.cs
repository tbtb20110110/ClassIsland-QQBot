using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ClassIsland.QQBot.Services;

/// <summary>
/// Sends replies to QQ group or C2C conversations. These are reply APIs and do not imply unrestricted proactive push.
/// </summary>
public sealed class QQMessageSender(HttpClient httpClient)
{
    private const string ApiBase = "https://api.sgroup.qq.com";

    public Task SendGroupReplyAsync(
        string accessToken,
        string groupOpenId,
        string messageId,
        string content,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupOpenId);
        return SendAsync(
            $"/v2/groups/{Uri.EscapeDataString(groupOpenId)}/messages",
            accessToken,
            new MessageRequest(0, content, messageId),
            cancellationToken);
    }

    public Task SendC2CReplyAsync(
        string accessToken,
        string userOpenId,
        string messageId,
        string content,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userOpenId);
        return SendAsync(
            $"/v2/users/{Uri.EscapeDataString(userOpenId)}/messages",
            accessToken,
            new MessageRequest(0, content, messageId),
            cancellationToken);
    }

    private async Task SendAsync(
        string path,
        string accessToken,
        MessageRequest payload,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, ApiBase + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("QQBot", accessToken);
        request.Content = JsonContent.Create(payload);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException(
                $"QQ message send failed with HTTP {(int)response.StatusCode}: {body}",
                null,
                response.StatusCode);
        }
    }

    private sealed record MessageRequest(
        [property: JsonPropertyName("msg_type")] int MessageType,
        [property: JsonPropertyName("content")] string Content,
        [property: JsonPropertyName("msg_id")] string MessageId);
}
