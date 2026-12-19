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
    QQNotificationSettingsStore preferencesStore,
    UsbCameraService camera,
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

        _ = HandleCommandAsync(message, content, response);
    }

    private async Task HandleCommandAsync(QQGatewayEvent message, string rawContent, string response)
    {
        try
        {
            var command = rawContent.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault()?.TrimStart('@', '　') ?? "";
            if (response == "__CAMERA_COMMAND__")
            {
                var preferences = preferencesStore.Load();
                var admins = preferences.AdminUserOpenIds
                    .Split(new[] { ',', ';', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (string.IsNullOrWhiteSpace(message.UserOpenId) ||
                    !admins.Contains(message.UserOpenId, StringComparer.Ordinal))
                {
                    await SendReplySafelyAsync(message, "无权限：摄像头操作仅限已配置的管理员 OpenID。");
                    return;
                }

                string result = command switch
                {
                    "拍照" => "照片已保存：" + await camera.CapturePhotoAsync(),
                    "开始录像" => "录像已启动（无音频，最长 5 分钟自动停止）：" + await camera.StartRecordingAsync(),
                    "停止录像" => "录像已停止：" + (await camera.StopRecordingAsync() ?? "当前没有录像"),
                    "录像状态" => camera.GetStatus(),
                    "查看照片" => FormatFiles(camera.ListRecentFiles("照片")),
                    "查看录像" => FormatFiles(camera.ListRecentFiles("视频")),
                    _ => "未知摄像头指令。"
                };
                await SendReplySafelyAsync(message, result);
                return;
            }

            await SendReplySafelyAsync(message, response);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "QQ command failed: {Command}", command);
            await SendReplySafelyAsync(message, "操作失败：" + ex.Message);
        }
    }

    private static string FormatFiles(IReadOnlyList<string> files) =>
        files.Count == 0 ? "没有找到文件。" :
        "最近文件（本机路径）：\\n" + string.Join("\\n", files.Select(Path.GetFileName));

    private async Task HandleCommandAsync(QQGatewayEvent message, string rawContent, string response)
    {
        var command = rawContent.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault()?.TrimStart('@', '　') ?? "";
        try
        {
            if (response == "__CAMERA_COMMAND__")
            {
                var admins = preferencesStore.Load().AdminUserOpenIds
                    .Split(new[] { ',', ';', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (string.IsNullOrWhiteSpace(message.UserOpenId) ||
                    !admins.Contains(message.UserOpenId, StringComparer.Ordinal))
                {
                    await SendReplySafelyAsync(message, "无权限：摄像头操作仅限已配置的管理员 OpenID。");
                    return;
                }

                var result = command switch
                {
                    "拍照" => "照片已保存：" + await camera.CapturePhotoAsync(),
                    "开始录像" => "录像已启动（无音频，最长 5 分钟自动停止）：" + await camera.StartRecordingAsync(),
                    "停止录像" => "录像已停止：" + (await camera.StopRecordingAsync() ?? "当前没有录像"),
                    "录像状态" => camera.GetStatus(),
                    "查看照片" => FormatFiles(camera.ListRecentFiles("照片")),
                    "查看录像" => FormatFiles(camera.ListRecentFiles("视频")),
                    _ => "未知摄像头指令。"
                };
                await SendReplySafelyAsync(message, result);
                return;
            }

            await SendReplySafelyAsync(message, response);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "QQ command failed: {Command}", command);
            await SendReplySafelyAsync(message, "操作失败：" + ex.Message);
        }
    }

    private static string FormatFiles(IReadOnlyList<string> files) =>
        files.Count == 0 ? "没有找到文件。" :
        "最近文件（本机路径）：\n" + string.Join("\n", files.Select(Path.GetFileName));

    private string? ResolveCommand(string content)
    {
        var parts = content.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return null;

        var command = parts[0].TrimStart('@', '　');
        if (command is "课表帮助" or "帮助" or "摄像头帮助")
            return "课表：课表 / 明日课表 / 课表 YYYY-MM-DD / 当前课程\n摄像头（管理员）：拍照、开始录像、停止录像、录像状态、查看照片、查看录像";

        if (command is "拍照" or "开始录像" or "停止录像" or "录像状态" or "查看照片" or "查看录像")
            return "__CAMERA_COMMAND__";

        if (command is "当前课程" or "现在上什么")
            return schedule.GetCurrentStatus();

        if (command == "课表" && parts.Length > 1)
        {
            if (!schedule.TryParseDate(parts[1], out var date))
                return "日期格式不正确。请使用：课表 YYYY-MM-DD";
            return schedule.GetSchedule(date);
        }

        if (command is "课表" or "今日课表")
            return schedule.GetSchedule(DateTime.Today);

        if (command is "明日课表" or "明天课表")
            return schedule.GetSchedule(DateTime.Today.AddDays(1));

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
