using System.Collections.Concurrent;
using ClassIsland.Core.Abstractions.Services.NotificationProviders;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Models.Notification;
using ClassIsland.QQBot.Models;

namespace ClassIsland.QQBot.Services;

[NotificationProviderInfo("6E35D9C1-2C37-4E2A-8F8A-6E35D9C12C37", "QQ 机器人消息", "QQ", "将 QQ 官方机器人收到的群聊与私聊消息显示为 ClassIsland 提醒。")]
public sealed class QQNotificationProvider : NotificationProviderBase
{
    private readonly QQGatewayClient _gateway;
    private readonly QQNotificationSettingsStore _settings;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _seenEvents = new(StringComparer.Ordinal);

    public QQNotificationProvider(QQGatewayClient gateway, QQNotificationSettingsStore settings)
    {
        _gateway = gateway;
        _settings = settings;
        _gateway.EventReceived += OnEventReceived;
    }

    private void OnEventReceived(object? sender, QQGatewayEvent message)
    {
        var preferences = _settings.Load();
        var isC2C = message.EventType == "C2C_MESSAGE_CREATE";
        if (isC2C && !preferences.NotifyC2CMessages) return;
        if (!isC2C && !preferences.NotifyGroupMessages) return;
        if (!isC2C && preferences.OnlyAtMessagesInGroups && message.EventType != "GROUP_AT_MESSAGE_CREATE") return;

        var allowedIds = preferences.AllowedUserOpenIds
            .Split(new[] { '\r', '\n', ',', ';', '，', '；' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (allowedIds.Length > 0 &&
            (string.IsNullOrWhiteSpace(message.UserOpenId) || !allowedIds.Contains(message.UserOpenId, StringComparer.Ordinal)))
            return;

        var key = string.IsNullOrWhiteSpace(message.MessageId) ? message.EventId : message.MessageId;
        var now = DateTimeOffset.UtcNow;
        if (!_seenEvents.TryAdd(key, now)) return;
        if (_seenEvents.Count > 256)
        {
            foreach (var old in _seenEvents.Where(x => now - x.Value > TimeSpan.FromMinutes(10)))
                _seenEvents.TryRemove(old.Key, out _);
        }

        var source = isC2C ? "QQ 私聊" : "QQ 群聊";
        if (!string.IsNullOrWhiteSpace(message.DisplayName)) source += " · " + message.DisplayName.Trim();
        var content = string.IsNullOrWhiteSpace(message.Content) ? "(无文本内容)" : message.Content.Trim();
        if (message.Attachments.Count > 0)
        {
            var files = message.Attachments.Take(3).Select(x =>
                string.IsNullOrWhiteSpace(x.FileName) ? (x.Url ?? "附件") : x.FileName);
            content += Environment.NewLine + "附件：" + string.Join("、", files);
            if (message.Attachments.Count > 3) content += $" 等 {message.Attachments.Count} 个";
        }
        if (content.Length > 800) content = content[..800] + "…";

        ShowNotification(new NotificationRequest
        {
            MaskContent = NotificationContent.CreateTwoIconsMask(source),
            OverlayContent = NotificationContent.CreateSimpleTextContent(content)
        });
    }
}
