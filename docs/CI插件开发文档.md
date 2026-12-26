# ClassIsland（CI）插件开发文档

## 1. 项目定位

本项目是运行在 Windows 版 ClassIsland 2.x 进程内的插件，通过 QQ 官方机器人 Gateway 接收消息，并将消息转为 ClassIsland 通知；同时提供基于当前 ClassIsland 档案的课表查询，以及经管理员授权的 USB 摄像头抓拍/录像入口。

当前工程目标框架为 `net8.0-windows`，使用 `ClassIsland.PluginSdk 2.0.1.1`，目标平台为 x64。最低兼容目标为 ClassIsland 2.0.1.1；不得让插件程序集静态引用 `ClassIsland.Core, Version=2.1.1.1`，否则旧版宿主会在 `GetExportedTypes()` 阶段因缺少程序集而加载失败。新版本 API 应通过运行时探测和兼容适配层调用。当前 CI 只能验证编译与打包，2.0.1.1 实机加载仍需单独验收。

## 2. 工程结构

```text
src/ClassIsland.QQBot/
├── ClassIsland.QQBot.csproj
├── manifest.yml
├── Plugin.cs
├── Models/
│   └── QQBotCredentials.cs
├── Services/
│   ├── QQAccessTokenClient.cs
│   ├── QQGatewayClient.cs
│   ├── QQCredentialStore.cs
│   ├── QQNotificationProvider.cs
│   ├── QQNotificationSettingsStore.cs
│   ├── QQMessageSender.cs
│   ├── QQScheduleService.cs
│   ├── QQCommandService.cs
│   └── UsbCameraService.cs
└── Views/
    └── QQBotSettingsPage.cs
```

## 3. 插件入口与依赖注入

入口类为 `Plugin : PluginBase`，通过 `[PluginEntrance]` 标记。依赖在 `Initialize(HostBuilderContext, IServiceCollection)` 中注册：

- `QQCredentialStore`：凭证 DPAPI 加密存储。
- `QQNotificationSettingsStore`：通知筛选与管理员 OpenID 配置。
- `QQAccessTokenClient`：获取和缓存 QQ App Access Token。
- `QQGatewayClient`：WebSocket Gateway 生命周期、心跳和重连。
- `QQMessageSender`：群聊/C2C 消息回复。
- `QQScheduleService`：读取当前 ClassIsland 课表。
- `UsbCameraService`：USB 摄像头采集。
- `QQCommandService`：处理机器人指令。
- `QQNotificationProvider`：注册 ClassIsland 通知提供方。
- `PluginLifecycleService`：插件启动时读取凭证并连接 Gateway。

新增服务时，先判断其生命周期。持有全局连接或设备资源的服务通常注册为 Singleton；后台生命周期服务通过 `AddHostedService` 注册。

## 4. 设置页与 Liquid Glass 视觉规范

设置页位于 `Views/QQBotSettingsPage.cs`，继承 `SettingsPageBase`，通过 `[SettingsPageInfo]` 注册。

当前实现包含：
- 顶部机器人控制中心横幅。
- 连接状态与摘要卡片。
- “连接设置”“消息管理”“摄像头权限”三个设置页签。
- 半透明卡片、圆角、浅/深主题配色和渐变横幅。

主题色读取 Avalonia 当前 `ActualThemeVariant`。现有页面在构造时读取主题；如果后续要求运行中切换主题即时刷新，应将画刷更新抽为主题服务或监听主题变更，而不是假设当前字段会自动更新。

### 页面设计约束

1. 保持 ClassIsland 设置页原生导航与窗口框架，不伪造独立桌面客户端。
2. 玻璃效果以半透明背景、细边框和轻量渐变实现；文字与输入框必须保持足够对比度。
3. 所有按钮必须对应真实动作；未实现功能应显示“规划中/尚未开放”，不能做成看似可用的假按钮。
4. 对凭证、OpenID、摄像头等敏感字段提供明确说明。
5. 浅色和深色主题均需检查输入框、提示文字、状态色和焦点边框的可读性。

## 5. 课表服务接入

`QQScheduleService` 通过 ClassIsland 的 `ILessonsService` 与 `IProfileService` 读取当前档案。不要在机器人侧维护第二份课表数据库，以免与 ClassIsland 当前档案不同步。

目前支持今日/指定日期课表、明日课表、当前课程和下一节课程信息。课表内容为空时应返回明确提示，不应生成虚构课程。

## 6. USB 摄像头服务

`UsbCameraService` 使用 OpenCvSharp 打开 Windows USB 摄像头，默认设备索引为 0，优先尝试 DirectShow，失败后回退 Media Foundation。照片为 JPG，录像为 MP4，无音频，单次录像最长 5 分钟。

媒体按日期保存到插件配置目录下：
- `ClassroomMedia/Photos/yyyy-MM-dd/`
- `ClassroomMedia/Videos/yyyy-MM-dd/`

摄像头操作必须先由 QQ 用户 OpenID 管理员白名单授权。设备访问失败时应提示检查 USB 连接、Windows 摄像头隐私权限及设备占用情况。

## 7. 构建与调试

仓库使用 GitHub Actions 的 Windows Runner：
1. Checkout。
2. 安装 .NET 8 SDK。
3. `dotnet restore src/ClassIsland.QQBot/ClassIsland.QQBot.csproj`。
4. `dotnet publish src/ClassIsland.QQBot/ClassIsland.QQBot.csproj -c Release -p:CreateCipx=true`。
5. 上传 Release 输出和 cipx 包为 Artifact。

本项目没有在 Linux/macOS 上验证插件运行。构建成功只证明编译/打包流程通过，不等同于在目标 ClassIsland 主机上完成设备和平台联调。

## 8. 扩展建议

- 将设置页拆成连接、消息、身份、作业、课表、设备、文件等独立 ViewModel/页面。
- 为摄像头增加设备枚举与选择、可见采集状态、操作审计记录。
- 为长时间运行的后台任务增加取消、异常恢复和资源释放测试。
- 为命令解析和课表服务补充单元测试。
- QQ 富媒体上传、文件下载及交互按钮需先实现并验证对应平台 API 权限，再开放 UI。
