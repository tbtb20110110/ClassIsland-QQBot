using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.QQBot.Models;
using ClassIsland.QQBot.Services;

namespace ClassIsland.QQBot.Views;

[SettingsPageInfo("classisland.qqbot.settings", "QQ 机器人", "\ue713", "\ue713")]
public sealed class QQBotSettingsPage : SettingsPageBase
{
    private readonly QQCredentialStore _store;
    private readonly QQGatewayClient _gateway;
    private readonly TextBox _appId;
    private readonly TextBox _appSecret;
    private readonly TextBlock _status;

    public QQBotSettingsPage(QQCredentialStore store, QQGatewayClient gateway)
    {
        _store = store;
        _gateway = gateway;
        var existing = store.Load();
        _appId = new TextBox { Text = existing?.AppId ?? "1906753047", Watermark = "QQ 机器人 AppID", MinWidth = 320 };
        _appSecret = new TextBox { Watermark = "粘贴 AppSecret（只在本机输入）", PasswordChar = '●', MinWidth = 320 };
        _status = new TextBlock { Text = existing is null ? "尚未配置。AppSecret 不会上传到 GitHub。" : "已保存凭证（AppSecret 已使用 Windows DPAPI 加密）。", TextWrapping = TextWrapping.Wrap };

        var save = new Button { Content = "保存并连接", HorizontalAlignment = HorizontalAlignment.Left };
        save.Click += async (_, _) =>
        {
            try
            {
                var credentials = new QQBotCredentials(_appId.Text ?? "", _appSecret.Text ?? "");
                _store.Save(credentials);
                _appSecret.Text = "";
                await _gateway.StartAsync(credentials);
                _status.Text = "凭证已加密保存，正在连接 QQ Gateway。";
            }
            catch (Exception ex) { _status.Text = "保存或连接失败：" + ex.Message; }
        };

        var stop = new Button { Content = "断开连接", HorizontalAlignment = HorizontalAlignment.Left };
        stop.Click += async (_, _) =>
        {
            await _gateway.StopAsync();
            _status.Text = "已请求断开 QQ Gateway。";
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
                    _status
                }
            }
        };
    }
}
