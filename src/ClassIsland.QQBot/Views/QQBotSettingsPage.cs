using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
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
    private readonly TextBox _managementAdmins;
    private readonly bool _dark;
    private bool _suppressStatusUpdate;

    public QQBotSettingsPage(QQCredentialStore store, QQGatewayClient gateway, QQNotificationSettingsStore preferencesStore)
    {
        _store = store;
        _gateway = gateway;
        _preferencesStore = preferencesStore;
        _dark = Application.Current?.ActualThemeVariant == ThemeVariant.Dark;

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
            FontSize = 18,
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
            MinHeight = 96,
            TextWrapping = TextWrapping.Wrap
        };
        _managementAdmins = new TextBox
        {
            Text = preferences.ManagementAdminOpenIds,
            Watermark = "作业管理管理员 QQ OpenID；每行一个",
            AcceptsReturn = true,
            MinHeight = 96,
            TextWrapping = TextWrapping.Wrap
        };
        _allowedUsers = new TextBox
        {
            Text = preferences.AllowedUserOpenIds,
            Watermark = "留空表示不按用户 OpenID 过滤；多个 ID 可换行或逗号分隔",
            AcceptsReturn = true,
            MinHeight = 96,
            TextWrapping = TextWrapping.Wrap
        };

        _gateway.StatusChanged += OnGatewayStatusChanged;
        UpdateGatewayStatus(_gateway.Status);

        var saveConnection = PrimaryButton("保存凭证并连接");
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

        var disconnect = SecondaryButton("断开连接");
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

        var saveFilters = PrimaryButton("保存设置");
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
                    AdminUserOpenIds = _adminUsers.Text ?? "",
                    ManagementAdminOpenIds = _managementAdmins.Text ?? ""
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
            Content = GlassCard(new StackPanel
            {
                Spacing = 14,
                MaxWidth = 820,
                Children =
                {
                    SectionTitle("QQ 开放平台凭证"),
                    Hint("在运行 ClassIsland 的电脑本机输入机器人凭证。AppSecret 使用 Windows DPAPI CurrentUser 加密保存，不会写入 GitHub 仓库或普通日志。"),
                    Field("AppID", _appId),
                    Field("AppSecret", _appSecret),
                    Hint("如果密钥此前已保存，更新连接时 AppSecret 可以留空；只有更换密钥时才重新输入。"),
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
            })
        };

        var messageTab = new TabItem
        {
            Header = "消息管理",
            Content = GlassCard(new StackPanel
            {
                Spacing = 14,
                MaxWidth = 820,
                Children =
                {
                    SectionTitle("接收范围"),
                    _notifyGroups,
                    _notifyC2C,
                    _onlyAt,
                    Hint("这些选项控制插件是否将收到的群聊或私聊消息显示为 ClassIsland 通知。实际可接收的事件仍由 QQ 开放平台权限决定。"),
                    SectionTitle("用户白名单"),
                    Field("允许通知的用户 OpenID（可选）", _allowedUsers),
                    Hint("留空时不启用用户白名单过滤。配置后，只有列表中的用户消息会进入通知流程。"),
                    saveFilters
                }
            })
        };

        var permissionTab = new TabItem
        {
            Header = "摄像头权限",
            Content = GlassCard(new StackPanel
            {
                Spacing = 14,
                MaxWidth = 820,
                Children =
                {
                    SectionTitle("摄像头远程操作管理员"),
                    Hint("仅列表中的 QQ 用户 OpenID 可以通过机器人指令触发 USB 摄像头拍照、开始录像和停止录像。每行填写一个管理员 OpenID；留空时远程摄像头操作默认拒绝。"),
                    _adminUsers,
                    Hint("摄像头采集应由授权人员发起，并确保现场知情。录像最长 5 分钟，当前媒体保存在运行 ClassIsland 的 Windows 电脑本地。"),
                    saveFilters
                }
            })
        };

        var identityTab = new TabItem
        {
            Header = "身份与作业权限",
            Content = GlassCard(new StackPanel
            {
                Spacing = 14,
                MaxWidth = 820,
                Children =
                {
                    SectionTitle("作业管理管理员"),
                    Hint("只有列表中的 QQ OpenID 可以发布作业。学生可以查询作业并提交文本；称呼由用户通过“设置称呼 新称呼”自行设置。"),
                    _managementAdmins,
                    Hint("每行填写一个管理人员 OpenID。留空时拒绝远程发布作业；摄像头管理员名单与此名单相互独立。"),
                    SectionTitle("已实现的 QQ 指令"),
                    Hint("我的身份 · 设置称呼 新称呼 · 作业 · 作业详情 编号 · 发布作业 科目 | 内容 | YYYY-MM-DD · 提交作业 编号 | 内容"),
                    saveFilters
                }
            })
        };

        var overviewTab = new TabItem
        {
            Header = "功能概览",
            Content = GlassCard(new StackPanel
            {
                Spacing = 14,
                MaxWidth = 820,
                Children =
                {
                    SectionTitle("当前可用功能"),
                    Hint("以下项目已有基础实现；最终可用性仍需在目标 Windows + ClassIsland 环境中联调。"),
                    new Border
                    {
                        CornerRadius = new CornerRadius(14),
                        Padding = new Thickness(14),
                        Background = new SolidColorBrush(Color.FromArgb(_dark ? (byte)48 : (byte)105, 42, 180, 120)),
                        Child = new StackPanel
                        {
                            Spacing = 6,
                            Children =
                            {
                                new TextBlock { Text = "已实现", FontSize = 15, FontWeight = FontWeight.SemiBold },
                                Hint("QQ Gateway 连接与重连 · ClassIsland 消息通知 · 课表查询 · 管理员授权 USB 摄像头抓拍/录像")
                            }
                        }
                    },
                    SectionTitle("后续开发"),
                    Hint("作业发布/提交/统计、文件上传下载、机器人称呼与身份资料、QQ 富媒体交互卡片、摄像头设备选择及采集审计尚未完成。对应功能不会显示为已启用状态。"),
                    SectionTitle("安全边界"),
                    Hint("摄像头操作仅限管理员 OpenID；录像无音频且最长 5 分钟。QQ 事件和消息能力受开放平台权限约束。AppSecret 仅在本机输入并使用 Windows DPAPI 加密保存。")
                }
            })
        };

        var hero = new Border
        {
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(22),
            Background = HeroBrush(),
            BorderBrush = GlassBorderBrush(),
            BorderThickness = new Thickness(1),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 7,
                        Children =
                        {
                            new TextBlock { Text = "ClassIsland · QQ Bot", FontSize = 13, Opacity = 0.78 },
                            new TextBlock { Text = "机器人控制中心", FontSize = 26, FontWeight = FontWeight.Bold },
                            new TextBlock
                            {
                                Text = "连接、消息、身份权限与课堂设备管理",
                                FontSize = 14,
                                Opacity = 0.82
                            }
                        }
                    },
                    new Border
                    {
                        CornerRadius = new CornerRadius(18),
                        Padding = new Thickness(16, 10),
                        Background = new SolidColorBrush(Color.FromArgb(_dark ? (byte)42 : (byte)110, 255, 255, 255)),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock { Text = "LIQUID GLASS", FontSize = 11, FontWeight = FontWeight.Bold }
                    }
                }
            }
        };

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 18,
                Margin = new Thickness(22),
                Children =
                {
                    hero,
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,*,*"),
                        ColumnSpacing = 12,
                        Children =
                        {
                            SummaryTile("消息通知", "群聊 · 私聊", "消息管理", 0),
                            SummaryTile("课堂工具", "课表 · 作业", "课堂功能", 1),
                            SummaryTile("设备权限", "USB 摄像头", "摄像头权限", 2)
                        }
                    },
                    new TabControl
                    {
                        MinHeight = 440,
                        Items = { connectionTab, messageTab, identityTab, permissionTab, overviewTab }
                    }
                }
            }
        };
    }

    private Control SummaryTile(string title, string subtitle, string tab, int column)
    {
        var tile = GlassCard(new StackPanel
        {
            Spacing = 5,
            Children =
            {
                new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = subtitle, FontSize = 12, Opacity = 0.72 }
            }
        }, 12);
        Grid.SetColumn(tile, column);
        return tile;
    }

    private Border GlassCard(Control content, double padding = 20) => new()
    {
        CornerRadius = new CornerRadius(20),
        Padding = new Thickness(padding),
        Background = new SolidColorBrush(Color.FromArgb(_dark ? (byte)38 : (byte)150, _dark ? (byte)25 : (byte)255, _dark ? (byte)38 : (byte)255, _dark ? (byte)68 : (byte)255)),
        BorderBrush = GlassBorderBrush(),
        BorderThickness = new Thickness(1),
        Child = content
    };

    private IBrush GlassBorderBrush() =>
        new SolidColorBrush(Color.FromArgb(_dark ? (byte)72 : (byte)150, 255, 255, 255));

    private IBrush HeroBrush() => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse(_dark ? "#263B75" : "#B8D8FF"), 0),
            new GradientStop(Color.Parse(_dark ? "#172B4D" : "#E6F2FF"), 0.55),
            new GradientStop(Color.Parse(_dark ? "#34245C" : "#DCE8FF"), 1)
        }
    };

    private static Button PrimaryButton(string text) => new()
    {
        Content = text,
        MinWidth = 130,
        Padding = new Thickness(18, 10),
        CornerRadius = new CornerRadius(12)
    };

    private static Button SecondaryButton(string text) => new()
    {
        Content = text,
        MinWidth = 110,
        Padding = new Thickness(18, 10),
        CornerRadius = new CornerRadius(12)
    };

    private static TextBlock SectionTitle(string title) => new()
    {
        Text = title,
        FontSize = 18,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 6, 0, 0)
    };

    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Opacity = 0.72,
        FontSize = 12
    };

    private static StackPanel Field(string label, Control control) => new()
    {
        Spacing = 6,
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
