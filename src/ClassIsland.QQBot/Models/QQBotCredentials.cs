namespace ClassIsland.QQBot.Models;

public sealed record QQBotCredentials(string AppId, string AppSecret)
{
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(AppId) &&
        !string.IsNullOrWhiteSpace(AppSecret);
}

public sealed record QQGatewayEvent(
    string EventType,
    string EventId,
    string? MessageId,
    string? Content,
    string? GroupOpenId,
    string? UserOpenId,
    DateTimeOffset ReceivedAt,
    string RawJson);

public sealed record QQGatewayStatus(
    bool Connected,
    string State,
    DateTimeOffset? ConnectedAt,
    string? LastError);
