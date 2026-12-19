using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.QQBot.Models;
using ClassIsland.QQBot.Services;

namespace ClassIsland.QQBot.Views;

[SettingsPageInfo("classisland.qqbot.settings", "QQ 机器人", "\\ue713", "\\ue713")]
public sealed class QQBotSettingsPage : SettingsPageBase
{
    private readonly QQCredentialStore _store;
    private readonly QQGatewayClient _gateway;
    private readonly QQNotificationSettingsStore _preferencesStore;
    private readonly TextBox _appId;
    private readonly TextBox _appSecret;
    private readonly TextBlock _status;
    private readonly CheckBox _notifyGroups;
    private readonly CheckBox _notifyC2C;
    private readonly CheckBox _onlyAt;
    private readonly TextBox _allowedUsers;
    private readonly TextBox _adminUsers;

    public QQBotSettingsPage(QQCredentialStore store, QQGatewayClient gateway, QQNotificationSettingsStore preferencesStore)
    {
        _store = store;
        _gateway = gateway;
        _preferencesStore = preferencesStore;
        var existing = store.Load();
        var preferences = preferencesStore.Load();

        _appId = new TextBox { Text = existing?.AppId ?? "1906753047", Watermark = "QQ 机器人 AppID", MinWidth = 320 };
        _appSecret = new TextBox { Watermark = "粘贴 AppSecret（只在本机输入）", PasswordChar = '●', MinWidth = 320 };
        _status = new TextBlock
        {
            Text = existing is null
                ? "尚未配置。AppSecret 不会上传到 GitHub。"
                : "已保存凭证（AppSecret 已使用 Windows DPAPI 加密）。",
            TextWrapping = TextWrapping.Wrap
        };

        _notifyGroups = new CheckBox { Content = "接收群聊消息通知", IsChecked = preferences.NotifyGroupMessages };
        _notifyC2C = new CheckBox { Content = "接收 C2C 私聊通知", IsChecked = preferences.NotifyC2CMessages };
        _onlyAt = new CheckBox { Content = "群聊仅显示 @机器人的消息", IsChecked = preferences.OnlyAtMessagesInGroups };
        _adminUsers = new TextBox { Text = preferences.AdminUserOpenIds, Watermark = "管理员 QQ OpenID（每行一个）", AcceptsReturn = true, MinHeight = 64, TextWrapping = TextWrapping.Wrap };
        _allowedUsers = new TextBox
        {
            Text = preferences.AllowedUserOpenIds,
            Watermark = "留空表示所有用户；多个 OpenID 可用换行或逗号分隔",
            AcceptsReturn = true,
            MinHeight = 64,
            TextWrapping = TextWrapping.Wrap
        };

        _gateway.StatusChanged += OnGatewayStatusChanged;
        UpdateGatewayStatus(_gateway.Status);

        var save = new Button { Content = "保存并连接", HorizontalAlignment = HorizontalAlignment.Left };
        save.Click += async (_, _) =>
        {
            try
            {
                var credentials = new QQBotCredentials((_appId.Text ?? "").Trim(), (_appSecret.Text ?? "").Trim());
                if (!credentials.IsValid)
                    throw new ArgumentException("请填写 AppID 和 AppSecret。");

                _store.Save(credentials);
                _appSecret.Text = "";
                await _gateway.StopAsync();
                await _gateway.StartAsync(credentials);
                _status.Text = "凭证已加密保存，正在连接 QQ Gateway…";
            }
            catch (Exception ex)
            {
                _status.Text = "保存或连接失败：" + ex.Message;
            }
        };

        var saveFilters = new Button { Content = "保存通知筛选", HorizontalAlignment = HorizontalAlignment.Left };
        saveFilters.Click += (_, _) =>
        {
            try
            {
                _preferencesStore.Save(new QQBotPreferences
                {
                    NotifyGroupMessages = _notifyGroups.IsChecked == true,
                    NotifyC2CMessages = _notifyC2C.IsChecked == true,
                    OnlyAtMessagesInGroups = _onlyAt.IsChecked == true,
                    AllowedUserOpenIds = _allowedUsers.Text ?? "",
                    AdminUserOpenIds = _adminUsers.Text ?? ""
                });
                _status.Text = "通知筛选与管理员设置已保存。";
            }
            catch (Exception ex)
            {
                _status.Text = "保存筛选失败：" + ex.Message;
            }
        };

        var stop = new Button { Content = "断开连接", HorizontalAlignment = HorizontalAlignment.Left };
        stop.Click += async (_, _) =>
        {
            try
            {
                await _gateway.StopAsync();
                _status.Text = "QQ Gateway 已断开。";
            }
            catch (Exception ex)
            {
                _status.Text = "断开连接失败：" + ex.Message;
            }
        };

        var intro = new TextBlock
        {
            Text = "在此页面本机输入 QQ 开放平台 AppID 与 AppSecret。密钥通过 Windows DPAPI CurrentUser 加密后保存在 ClassIsland 插件配置目录，不会写入仓库或日志。事件接收范围取决于 QQ 开放平台已授予的权限。",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 680
        };

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 14,
                Margin = new Thickness(24),
                Children =
                {
                    new TextBlock { Text = "QQ 官方机器人接入", FontSize = 22, FontWeight = FontWeight.SemiBold },
                    intro,
                    new TextBlock { Text = "AppID" },
                    _appId,
                    new TextBlock { Text = "AppSecret" },
                    _appSecret,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { save, stop } },
                    new TextBlock { Text = "通知筛选", FontSize = 18, FontWeight = FontWeight.SemiBold },
                    _notifyGroups,
                    _notifyC2C,
                    _onlyAt,
                    new TextBlock { Text = "摄像头管理员 OpenID（必须配置；每行一个）", FontWeight = FontWeight.SemiBold },
                    _adminUsers,\n                    new TextBlock { Text = "允许通知的用户 OpenID（可选）" },
                    _allowedUsers,
                    saveFilters,
                    _status
                }
            }
        };
    }

    private void OnGatewayStatusChanged(object? sender, QQGatewayStatus status) =>
        Dispatcher.UIThread.Post(() => UpdateGatewayStatus(status));

    private void UpdateGatewayStatus(QQGatewayStatus status)
    {
        if (status.Connected)
        {
            _status.Text = $"Gateway 已连接（{status.ConnectedAt:yyyy-MM-dd HH:mm:ss} UTC）。";
        }
        else if (!string.IsNullOrWhiteSpace(status.LastError))
        {
            _status.Text = "Gateway 未连接：" + status.LastError;
        }
        else
        {
            _status.Text = "Gateway 当前未连接。";
        }
    }
}
