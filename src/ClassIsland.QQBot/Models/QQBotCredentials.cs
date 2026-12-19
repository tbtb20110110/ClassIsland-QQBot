namespace ClassIsland.QQBot.Models;

public sealed record QQBotCredentials(string AppId, string AppSecret)
{
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(AppId) &&
        !string.IsNullOrWhiteSpace(AppSecret);
}

public sealed record QQAttachment(string? FileName, string? Url, string? ContentType);

public sealed record QQGatewayEvent(
    string EventType,
    string EventId,
    string? MessageId,
    string? Content,
    string? GroupOpenId,
    string? UserOpenId,
    string? DisplayName,
    IReadOnlyList<QQAttachment> Attachments,
    DateTimeOffset ReceivedAt,
    string RawJson);

public sealed record QQGatewayStatus(
    bool Connected,
    string State,
    DateTimeOffset? ConnectedAt,
    string? LastError);

public sealed record QQBotPreferences
{
    public bool NotifyGroupMessages { get; init; } = true;
    public bool NotifyC2CMessages { get; init; } = true;
    public bool OnlyAtMessagesInGroups { get; init; }
    public string AllowedUserOpenIds { get; init; } = "";
    public string AdminUserOpenIds { get; init; } = "";
    public string ManagementAdminOpenIds { get; init; } = "";
}
