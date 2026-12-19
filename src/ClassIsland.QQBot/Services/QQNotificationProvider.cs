using ClassIsland.Core.Abstractions.Services.NotificationProviders;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Models.Notification;
using ClassIsland.QQBot.Models;

namespace ClassIsland.QQBot.Services;

[NotificationProviderInfo("6E35D9C1-2C37-4E2A-8F8A-6E35D9C12C37", "QQ 机器人消息", "QQ", "将 QQ 官方机器人收到的群聊与私聊消息显示为 ClassIsland 提醒。")]
public sealed class QQNotificationProvider : NotificationProviderBase
{
    private readonly QQGatewayClient _gateway;

    public QQNotificationProvider(QQGatewayClient gateway)
    {
        _gateway = gateway;
        _gateway.EventReceived += OnEventReceived;
    }

    private void OnEventReceived(object? sender, QQGatewayEvent message)
    {
        var source = message.EventType == "C2C_MESSAGE_CREATE" ? "QQ 私聊" : "QQ 群聊";
        var content = string.IsNullOrWhiteSpace(message.Content) ? "(无文本内容或仅包含媒体)" : message.Content.Trim();
        if (content.Length > 800) content = content[..800] + "…";
        ShowNotification(new NotificationRequest
        {
            MaskContent = NotificationContent.CreateTwoIconsMask(source),
            OverlayContent = NotificationContent.CreateSimpleTextContent(content)
        });
    }
}
