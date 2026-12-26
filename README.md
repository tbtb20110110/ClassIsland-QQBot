# ClassIsland QQBot
YrBVqBXtGe2RqGg7Y0SvOsMrMsOvT1a9

将 QQ 官方机器人接入 ClassIsland 2.x：接收平台获准的群聊/C2C 消息并生成 ClassIsland 通知，同时提供课表查询与管理员授权的 USB 摄像头抓拍/录像入口。

## 当前功能

- QQ App Access Token 获取与缓存。
- Gateway WebSocket Identify、心跳、断线重连和 Session Resume。
- 解析 `GROUP_AT_MESSAGE_CREATE`、`GROUP_MESSAGE_CREATE`、`C2C_MESSAGE_CREATE`；实际事件可用性取决于 QQ 开放平台权限。
- ClassIsland 通知提供方，支持群聊/C2C 通知开关、群聊仅 @、用户 OpenID 白名单和消息去重。
- AppID/AppSecret 本机配置；AppSecret 通过 Windows DPAPI CurrentUser 加密保存。
- 课表查询：今日、明日、指定日期、当前课程与下一节课程，读取 ClassIsland 当前档案。
- USB 摄像头：管理员远程抓拍、开始/停止无音频录像、录像状态及最近文件名查询；单次录像最长 5 分钟。
- 群聊/C2C 消息回复 API 客户端。
- 用户身份称呼：`我的身份`、`设置称呼 新称呼`，按 QQ OpenID 本机保存。
- 作业基础流程：管理员发布文本作业，用户查询详情并提交/更新文本答案；作业数据保存在 ClassIsland 主机本机。

## 当前未实现

- 作业附件提交、批改评分、自动统计报表和学生名单同步。
- 文件中心上传/下载，以及将本机照片/录像作为 QQ 附件发送。
- 管理员批量维护用户身份资料（用户自助设置称呼已实现）。
- QQ 富媒体交互卡片和独立管理中心。
- 摄像头设备选择、本机采集状态提示及完整操作审计界面。

以上功能已纳入后续设计规划，但不能视为当前版本已具备。QQ 原生聊天窗口由 QQ 客户端控制，插件只能在平台允许的范围内发送消息，不能替换 QQ 客户端整体 UI。

## 文档

- [ClassIsland（CI）插件开发文档](docs/CI插件开发文档.md)
- [QQ 官方机器人开发文档](docs/QQ机器人开发文档.md)
- [功能与权限说明](docs/功能与权限说明.md)
- [部署与故障排查](docs/部署与故障排查.md)
- [Liquid Glass 界面设计与实现规范](docs/界面设计与实现规范.md)

## 兼容性

- 最低目标版本：ClassIsland 2.0.1.1。
- 工程目标框架：.NET 8 (`net8.0-windows`；SDK 固定为 `ClassIsland.PluginSdk 2.0.1.1`（对应 ClassIsland.Core 2.0.1.1 依赖基线）。
- 不得静态依赖仅存在于 ClassIsland 2.1.1.1+ 的 `ClassIsland.Core` 程序集版本或 API。
- 后续版本 API 必须通过运行时能力探测/兼容适配使用，确保旧版宿主可完成插件程序集加载。
- GitHub Actions 编译成功不等同于 ClassIsland 2.0.1.1 实机加载验证；最低版本验证完成前，兼容状态标记为待实测。

## 配置

在 ClassIsland 2.x 安装插件后，打开设置中的“QQ 机器人”页面，在运行 ClassIsland 的 Windows 电脑本机输入 AppID 和 AppSecret 并点击“保存凭证并连接”。不要把 AppSecret 发给任何人，也不要提交到 GitHub。

通知筛选和摄像头管理员 OpenID 白名单可在设置页配置。摄像头管理员名单必须填写；未授权用户不能执行摄像头指令。媒体保存在插件配置目录下的 `ClassroomMedia/Photos` 和 `ClassroomMedia/Videos`，按日期分目录。当前版本只在本机保存并列出文件名，尚未实现 QQ 文件上传/下载。

QQ 开放平台必须为机器人开通相应事件权限和 Gateway Intent。普通群消息事件只有在平台授予相应权限时才会送达；插件不能绕过平台审核。回复 API 也不代表可以无限制主动群发。

## 构建

仓库 GitHub Actions 使用 Windows Runner 和 .NET 8 SDK 构建插件并打包 cipx。构建产物在 Actions 对应运行记录的 Artifacts 中下载。

## 许可证\n\n当前仓库尚未包含 `LICENSE` 文件，因此暂不声明具体开源许可证。使用、分发或二次修改前，请先由仓库维护者确认并补充适用许可证。\n\n## 安全与限制

- 仓库不包含真实 AppSecret。
- 密钥仅在 ClassIsland 主机本机输入，并由 Windows DPAPI CurrentUser 加密。
- 如果更换 Windows 用户或系统配置文件损坏，原凭证可能无法解密，需要重新输入。
- 摄像头采集仅由管理员指令显式触发，不支持隐蔽持续采集；不录制音频，录像 5 分钟自动停止。
- 当前仍需在 Windows 上运行 ClassIsland 2.x 完成最终运行时验证；Actions 构建成功不等于已完成实机验证。
