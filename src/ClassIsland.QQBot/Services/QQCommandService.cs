using ClassIsland.QQBot.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace ClassIsland.QQBot.Services;

/// <summary>Handles timetable, assignment, identity and administrator-only camera commands.</summary>
public sealed class QQCommandService(
    QQGatewayClient gateway,
    QQScheduleService schedule,
    QQCredentialStore credentialStore,
    QQAccessTokenClient tokenClient,
    QQMessageSender messageSender,
    QQNotificationSettingsStore preferencesStore,
    QQIdentityStore identities,
    QQAssignmentService assignments,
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

        var content = Regex.Replace((message.Content ?? "").Trim(), @"<@!?[^>]+>", "").Trim();
        if (content.Length == 0)
            return;

        var response = ResolveCommand(content);
        if (response is not null)
            _ = HandleCommandAsync(message, content, response);
    }

    private async Task HandleCommandAsync(QQGatewayEvent message, string rawContent, string response)
    {
        var command = rawContent.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault()?.TrimStart('@', '　') ?? "";

        try
        {
            if (response == "__CAMERA_COMMAND__")
            {
                if (!IsCameraAdmin(message.UserOpenId))
                {
                    await SendReplySafelyAsync(message, "无权限：摄像头操作仅限已配置的摄像头管理员 OpenID。");
                    return;
                }

                var result = command switch
                {
                    "拍照" => "照片已保存到本机：" + Path.GetFileName(await camera.CapturePhotoAsync()),
                    "开始录像" => "录像已启动（无音频，最长 5 分钟自动停止）。",
                    "停止录像" => "录像已停止：" + (Path.GetFileName(await camera.StopRecordingAsync() ?? "") is { Length: > 0 } file ? file : "当前没有录像"),
                    "录像状态" => camera.GetStatus(),
                    "查看照片" => FormatFiles(camera.ListRecentFiles("照片")),
                    "查看录像" => FormatFiles(camera.ListRecentFiles("视频")),
                    _ => "未知摄像头指令。"
                };
                await SendReplySafelyAsync(message, result);
                return;
            }

            if (response == "__MY_IDENTITY__")
            {
                var current = string.IsNullOrWhiteSpace(message.UserOpenId)
                    ? null
                    : identities.GetDisplayName(message.UserOpenId);
                await SendReplySafelyAsync(message, current is null
                    ? $"当前称呼：{(string.IsNullOrWhiteSpace(message.DisplayName) ? "未设置" : message.DisplayName)}\\n可发送“设置称呼 新称呼”自定义称呼。"
                    : $"当前称呼：{current}");
                return;
            }

            if (response == "__SET_ALIAS__")
            {
                if (string.IsNullOrWhiteSpace(message.UserOpenId))
                {
                    await SendReplySafelyAsync(message, "当前消息缺少用户标识，无法保存称呼。");
                    return;
                }
                var alias = rawContent[(rawContent.IndexOf(' ') + 1)..].Trim();
                identities.SetDisplayName(message.UserOpenId, alias);
                await SendReplySafelyAsync(message, $"称呼已设置为：{alias}");
                return;
            }

            if (response == "__CREATE_ASSIGNMENT__")
            {
                if (!IsManagementAdmin(message.UserOpenId))
                {
                    await SendReplySafelyAsync(message, "无权限：发布作业仅限已配置的管理人员。");
                    return;
                }
                if (string.IsNullOrWhiteSpace(message.UserOpenId))
                    throw new InvalidOperationException("无法识别发布者身份。");

                var payload = rawContent[(rawContent.IndexOf(' ') + 1)..];
                var fields = payload.Split('|', StringSplitOptions.TrimEntries);
                if (fields.Length != 3 || !DateTime.TryParseExact(fields[2], "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var dueDate))
                {
                    await SendReplySafelyAsync(message, "格式：发布作业 科目 | 作业内容 | YYYY-MM-DD");
                    return;
                }

                var assignment = assignments.Create(fields[0], fields[1], dueDate, message.UserOpenId);
                await SendReplySafelyAsync(message,
                    $"作业发布成功\n编号：{assignment.Id}\n科目：{assignment.Subject}\n截止：{assignment.DueDate:yyyy-MM-dd}");
                return;
            }

            if (response == "__SUBMIT_ASSIGNMENT__")
            {
                if (string.IsNullOrWhiteSpace(message.UserOpenId))
                    throw new InvalidOperationException("无法识别提交者身份。");
                var payload = rawContent[(rawContent.IndexOf(' ') + 1)..];
                var fields = payload.Split('|', 2, StringSplitOptions.TrimEntries);
                if (fields.Length != 2)
                {
                    await SendReplySafelyAsync(message, "格式：提交作业 作业编号 | 提交内容");
                    return;
                }
                assignments.Submit(fields[0], message.UserOpenId, fields[1]);
                await SendReplySafelyAsync(message, $"作业 {fields[0].ToUpperInvariant()} 已记录提交。再次提交会覆盖自己的上一次文本提交。");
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

    private bool IsCameraAdmin(string? openId) => IsInList(openId, preferencesStore.Load().AdminUserOpenIds);

    private bool IsManagementAdmin(string? openId) => IsInList(openId, preferencesStore.Load().ManagementAdminOpenIds);

    private static bool IsInList(string? openId, string list) =>
        !string.IsNullOrWhiteSpace(openId) &&
        list.Split(new[] { ',', ';', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(openId, StringComparer.Ordinal);

    private static string FormatFiles(IReadOnlyList<string> files) =>
        files.Count == 0 ? "没有找到文件。" :
        "最近文件（保存在 ClassIsland 主机本机）：\n" +
        string.Join("\n", files.Select(Path.GetFileName));

    private string? ResolveCommand(string content)
    {
        var separator = content.IndexOf(' ');
        var command = (separator < 0 ? content : content[..separator]).TrimStart('@', '　');
        var hasArgument = separator >= 0 && content[(separator + 1)..].Trim().Length > 0;

        if (command is "课表帮助" or "帮助" or "摄像头帮助" or "作业帮助")
            return "课表：课表 / 明日课表 / 课表 YYYY-MM-DD / 当前课程\n身份：我的身份 / 设置称呼 新称呼\n作业：作业 / 作业详情 编号 / 发布作业 科目 | 内容 | YYYY-MM-DD / 提交作业 编号 | 内容\n摄像头（管理员）：拍照、开始录像、停止录像、录像状态、查看照片、查看录像";

        if (command == "我的身份")
            return "__MY_IDENTITY__";

        if (command == "设置称呼")
            return hasArgument ? "__SET_ALIAS__" : "格式：设置称呼 你希望机器人称呼你的名字";

        if (command == "作业")
            return FormatAssignments();

        if (command == "作业详情")
        {
            if (!hasArgument) return "格式：作业详情 作业编号";
            var id = content[(separator + 1)..].Trim();
            var item = assignments.Find(id);
            return item is null ? "未找到该作业编号。" :
                $"作业编号：{item.Id}\n科目：{item.Subject}\n内容：{item.Description}\n截止日期：{item.DueDate:yyyy-MM-dd}\n提交人数：{assignments.GetSubmissions(item.Id).Count}";
        }

        if (command == "发布作业")
            return hasArgument ? "__CREATE_ASSIGNMENT__" : "格式：发布作业 科目 | 作业内容 | YYYY-MM-DD";

        if (command == "提交作业")
            return hasArgument ? "__SUBMIT_ASSIGNMENT__" : "格式：提交作业 作业编号 | 提交内容";

        if (command is "拍照" or "开始录像" or "停止录像" or "录像状态" or "查看照片" or "查看录像")
            return "__CAMERA_COMMAND__";

        if (command is "当前课程" or "现在上什么")
            return schedule.GetCurrentStatus();

        if (command == "课表" && hasArgument)
        {
            if (!schedule.TryParseDate(content[(separator + 1)..].Trim(), out var date))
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

    private string FormatAssignments()
    {
        var items = assignments.List().Take(8).ToArray();
        if (items.Length == 0) return "当前没有已发布的作业。";
        return "作业列表：\n" + string.Join("\n\n", items.Select(a =>
            $"[{a.Id}] {a.Subject}\n截止：{a.DueDate:yyyy-MM-dd}\n{(a.Description.Length > 100 ? a.Description[..100] + "…" : a.Description)}"));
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
            logger.LogWarning(ex, "Failed to send QQ command reply.");
        }
    }
}
