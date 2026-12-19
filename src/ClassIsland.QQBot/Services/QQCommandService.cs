using ClassIsland.QQBot.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassIsland.QQBot.Services;

/// <summary>
/// Handles read-only timetable commands. Group commands must be sent as an @ mention;
/// C2C commands can be sent directly. All responses use QQ reply APIs.
/// </summary>
public sealed class QQCommandService(
    QQGatewayClient gateway,
    QQScheduleService schedule,
    QQCredentialStore credentialStore,
    QQAccessTokenClient tokenClient,
    QQMessageSender messageSender,
    ILogger<QQCommandService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        gateway.EventReceived += OnEventReceived;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        gateway.EventReceived -= OnEventReceived;
        return Task.CompletedTask;
    }

    private void OnEventReceived(object? sender, QQGatewayEvent message)
    {
        if (message.EventType is not ("C2C_MESSAGE_CREATE" or "GROUP_AT_MESSAGE_CREATE"))
            return;

        var content = (message.Content ?? "").Trim();
        if (content.Length == 0)
            return;

        var response = ResolveCommand(content);
        if (response is null)
            return;

        _ = SendReplySafelyAsync(message, response);
    }

    private string? ResolveCommand(string content)
    {
        var parts = content.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return null;

        var command = parts[0].TrimStart('@', '　');
        if (command is "课表帮助" or "帮助")
            return "课表指令：\n课表 / 今日课表：查询今天课表\n明日课表：查询明天课表\n课表 YYYY-MM-DD：查询指定日期\n当前课程：查询当前课程与下一节课";

        if (command is "当前课程" or "现在上什么")
            return schedule.GetCurrentStatus();

        if (command is "课表" or "今日课表")
            return schedule.GetSchedule(DateTime.Today);

        if (command is "明日课表" or "明天课表")
            return schedule.GetSchedule(DateTime.Today.AddDays(1));

        if (command == "课表" && parts.Length > 1)
        {
            if (!schedule.TryParseDate(parts[1], out var date))
                return "日期格式不正确。请使用：课表 YYYY-MM-DD";
            return schedule.GetSchedule(date);
        }

        if (command.StartsWith("课表", StringComparison.Ordinal) && command.Length > 2)
        {
            var dateText = command[2..];
            if (!schedule.TryParseDate(dateText, out var date))
                return "日期格式不正确。请使用：课表 YYYY-MM-DD";
            return schedule.GetSchedule(date);
        }

        return null;
    }

    private async Task SendReplySafelyAsync(QQGatewayEvent message, string content)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(message.MessageId))
                return;

            var credentials = credentialStore.Load();
            if (credentials is null)
                return;

            var token = await tokenClient.GetAccessTokenAsync(credentials, CancellationToken.None);
            if (message.EventType == "C2C_MESSAGE_CREATE" &&
                !string.IsNullOrWhiteSpace(message.UserOpenId))
            {
                await messageSender.SendC2CReplyAsync(token, message.UserOpenId, message.MessageId, content);
            }
            else if (message.EventType == "GROUP_AT_MESSAGE_CREATE" &&
                     !string.IsNullOrWhiteSpace(message.GroupOpenId))
            {
                await messageSender.SendGroupReplyAsync(token, message.GroupOpenId, message.MessageId, content);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to send QQ timetable command reply.");
        }
    }
}
