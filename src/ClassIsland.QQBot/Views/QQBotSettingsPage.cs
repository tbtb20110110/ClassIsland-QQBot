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
    private readonly TextBlock _connectionState;
    private readonly CheckBox _notifyGroups;
    private readonly CheckBox _notifyC2C;
    private readonly CheckBox _onlyAt;
    private readonly TextBox _allowedUsers;
    private readonly TextBox _adminUsers;
    private bool _suppressStatusUpdate;

    public QQBotSettingsPage(QQCredentialStore store, QQGatewayClient gateway, QQNotificationSettingsStore preferencesStore)
    {
        _store = store;
        _gateway = gateway;
        _preferencesStore = preferencesStore;

        var existing = store.Load();
        var preferences = preferencesStore.Load();

        _appId = new TextBox
        {
            Text = existing?.AppId ?? "1906753047",
            Watermark = "输入 QQ 开放平台 AppID",
            MinWidth = 320
        };
        _appSecret = new TextBox
        {
            Watermark = existing is null ? "输入 AppSecret" : "已保存密钥；留空则沿用现有密钥",
            PasswordChar = '●',
            MinWidth = 320
        };

        _status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        _connectionState = new TextBlock
        {
            FontSize = 16,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };

        _notifyGroups = new CheckBox { Content = "接收群聊消息通知", IsChecked = preferences.NotifyGroupMessages };
        _notifyC2C = new CheckBox { Content = "接收 C2C 私聊通知", IsChecked = preferences.NotifyC2CMessages };
        _onlyAt = new CheckBox { Content = "群聊仅显示 @机器人的消息", IsChecked = preferences.OnlyAtMessagesInGroups };

        _adminUsers = new TextBox
        {
            Text = preferences.AdminUserOpenIds,
            Watermark = "管理员 QQ OpenID；每行一个",
            AcceptsReturn = true,
            MinHeight = 88,
            TextWrapping = TextWrapping.Wrap
        };
        _allowedUsers = new TextBox
        {
            Text = preferences.AllowedUserOpenIds,
            Watermark = "留空表示不按用户 OpenID 过滤；多个 ID 可换行或逗号分隔",
            AcceptsReturn = true,
            MinHeight = 88,
            TextWrapping = TextWrapping.Wrap
        };

        _gateway.StatusChanged += OnGatewayStatusChanged;
        UpdateGatewayStatus(_gateway.Status);

        var saveConnection = new Button
        {
            Content = "保存凭证并连接",
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 140
        };
        saveConnection.Click += async (_, _) =>
        {
            _suppressStatusUpdate = true;
            try
            {
                var appId = (_appId.Text ?? "").Trim();
                var secretInput = (_appSecret.Text ?? "").Trim();
                var saved = _store.Load();
                var secret = string.IsNullOrEmpty(secretInput) ? saved?.AppSecret ?? "" : secretInput;
                var credentials = new QQBotCredentials(appId, secret);
                if (!credentials.IsValid)
                    throw new ArgumentException("请填写 AppID 和 AppSecret；已有密钥可留空沿用。");

                _store.Save(credentials);
                _appSecret.Text = "";
                await _gateway.StopAsync();
                await _gateway.StartAsync(credentials);
                _status.Text = "凭证已加密保存，正在连接 QQ Gateway。";
            }
            catch (Exception ex)
            {
                _status.Text = "连接操作失败：" + ex.Message;
            }
            finally
            {
                _suppressStatusUpdate = false;
                UpdateGatewayStatus(_gateway.Status);
            }
        };

        var disconnect = new Button
        {
            Content = "断开连接",
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 110
        };
        disconnect.Click += async (_, _) =>
        {
            try
            {
                await _gateway.StopAsync();
                _status.Text = "已请求断开 QQ Gateway。";
            }
            catch (Exception ex)
            {
                _status.Text = "断开连接失败：" + ex.Message;
            }
        };

        var saveFilters = new Button
        {
            Content = "保存消息与权限设置",
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 160
        };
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
                _status.Text = "消息筛选与摄像头管理员权限已保存。";
            }
            catch (Exception ex)
            {
                _status.Text = "保存设置失败：" + ex.Message;
            }
        };

        var connectionTab = new TabItem
        {
            Header = "连接设置",
            Content = new StackPanel
            {
                Spacing = 12,
                MaxWidth = 760,
                Children =
                {
                    SectionTitle("QQ 开放平台凭证"),
                    new TextBlock
                    {
                        Text = "在此电脑本机输入机器人凭证。AppSecret 使用 Windows DPAPI CurrentUser 加密保存在 ClassIsland 插件配置目录，不会写入 GitHub 仓库或普通日志。",
                        TextWrapping = TextWrapping.Wrap
                    },
                    Field("AppID", _appId),
                    Field("AppSecret", _appSecret),
                    new TextBlock
                    {
                        Text = "如果密钥此前已保存，更新连接时 AppSecret 可以留空；只有更换密钥时才重新输入。",
                        TextWrapping = TextWrapping.Wrap,
                        Opacity = 0.75
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Children = { saveConnection, disconnect }
                    },
                    SectionTitle("连接状态"),
                    _connectionState,
                    _status
                }
            }
        };

        var messageTab = new TabItem
        {
            Header = "消息管理",
            Content = new StackPanel
            {
                Spacing = 12,
                MaxWidth = 760,
                Children =
                {
                    SectionTitle("接收范围"),
                    _notifyGroups,
                    _notifyC2C,
                    _onlyAt,
                    new TextBlock
                    {
                        Text = "这些选项控制插件是否将收到的群聊或私聊消息显示为 ClassIsland 通知。实际可接收的事件仍由 QQ 开放平台权限决定。",
                        TextWrapping = TextWrapping.Wrap,
                        Opacity = 0.75
                    },
                    SectionTitle("用户白名单"),
                    new TextBlock { Text = "允许通知的用户 OpenID（可选）" },
                    _allowedUsers,
                    new TextBlock
                    {
                        Text = "留空时不启用用户白名单过滤。配置后，只有列表中的用户消息会进入通知流程。",
                        TextWrapping = TextWrapping.Wrap,
                        Opacity = 0.75
                    },
                    saveFilters
                }
            }
        };

        var permissionTab = new TabItem
        {
            Header = "摄像头权限",
            Content = new StackPanel
            {
                Spacing = 12,
                MaxWidth = 760,
                Children =
                {
                    SectionTitle("摄像头远程操作管理员"),
                    new TextBlock
                    {
                        Text = "仅列表中的 QQ 用户 OpenID 可以通过机器人指令触发 USB 摄像头拍照、开始录像和停止录像。每行填写一个管理员 OpenID；留空时远程摄像头操作默认拒绝。",
                        TextWrapping = TextWrapping.Wrap
                    },
                    _adminUsers,
                    new TextBlock
                    {
                        Text = "摄像头采集应由授权人员发起，并确保现场知情。录像最长 5 分钟，当前媒体保存在运行 ClassIsland 的 Windows 电脑本地。",
                        TextWrapping = TextWrapping.Wrap,
                        Opacity = 0.75
                    },
                    saveFilters
                }
            }
        };

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 16,
                Margin = new Thickness(24),
                Children =
                {
                    new TextBlock { Text = "QQ 机器人管理", FontSize = 24, FontWeight = FontWeight.SemiBold },
                    new TextBlock
                    {
                        Text = "管理连接、消息接收规则与摄像头操作权限。",
                        TextWrapping = TextWrapping.Wrap,
                        Opacity = 0.75
                    },
                    new TabControl
                    {
                        MinHeight = 420,
                        Items = { connectionTab, messageTab, permissionTab }
                    }
                }
            }
        };
    }

    private static TextBlock SectionTitle(string title) => new()
    {
        Text = title,
        FontSize = 18,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 8, 0, 2)
    };

    private static StackPanel Field(string label, Control control) => new()
    {
        Spacing = 5,
        Children =
        {
            new TextBlock { Text = label, FontWeight = FontWeight.SemiBold },
            control
        }
    };

    private void OnGatewayStatusChanged(object? sender, QQGatewayStatus status) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (!_suppressStatusUpdate)
                UpdateGatewayStatus(status);
        });

    private void UpdateGatewayStatus(QQGatewayStatus status)
    {
        if (status.Connected)
        {
            _connectionState.Text = "● 已连接";
            _connectionState.Foreground = Brushes.ForestGreen;
            _status.Text = status.ConnectedAt is { } connectedAt
                ? $"连接时间：{connectedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}"
                : "QQ Gateway 已连接。";
        }
        else if (!string.IsNullOrWhiteSpace(status.LastError))
        {
            _connectionState.Text = "● 连接异常 / 正在重试";
            _connectionState.Foreground = Brushes.IndianRed;
            _status.Text = "最近错误：" + status.LastError;
        }
        else
        {
            _connectionState.Text = "● 未连接";
            _connectionState.Foreground = Brushes.Gray;
            _status.Text = "当前未连接 QQ Gateway。";
        }
    }
}
