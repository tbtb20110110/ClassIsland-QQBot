# ClassIsland QQBot

将 QQ 官方机器人收到的群聊 @ 消息、获准的普通群消息和 C2C 私聊消息转为 ClassIsland 提醒。

## 功能

- QQ 官方机器人 App Access Token 获取。
- Gateway WebSocket Identify、心跳、断线重连和 Session Resume。
- 解析 GROUP_AT_MESSAGE_CREATE、GROUP_MESSAGE_CREATE、C2C_MESSAGE_CREATE。
- 在 ClassIsland 提醒中心注册“QQ 机器人消息”提醒提供方。
- 设置页配置 AppID / AppSecret；AppSecret 使用 Windows DPAPI CurrentUser 加密后保存在插件配置目录。
- 通知筛选：启用/关闭群聊和 C2C 私聊通知、群聊仅通知 @ 机器人消息、按用户 OpenID 白名单过滤。
- 消息通知包含发送者显示名和最多三个附件文件名；重复消息按消息 ID 去重。
- 群聊与私聊回复 API 客户端已实现，当前没有对外的回复操作界面。

## 配置与权限

在 ClassIsland 2.x 安装插件后，打开设置中的“QQ 机器人”页面，在本机输入 AppID 和 AppSecret 并点击“保存并连接”。不要把 AppSecret 发给任何人，也不要提交到 GitHub。

通知筛选可在同一页面配置。用户 OpenID 白名单留空时允许所有用户；填写后仅显示名单内用户的消息。群聊仅 @ 过滤依赖事件类型，必须同时获得相应 Gateway 事件权限。

QQ 开放平台必须为机器人开通相应事件权限和 Gateway Intent。GROUP_MESSAGE_CREATE 只有在平台授予普通群消息事件权限时才会收到；没有获批的权限无法由插件绕过。官方平台对主动消息推送有规则和频率限制，本插件不承诺无限制主动群发。

## 构建

仓库 GitHub Actions 使用 Windows runner 和 .NET 10 构建插件并打包 cipx。构建产物在 Actions 对应运行记录的 Artifacts 中下载。

## 安全与限制

- 仓库不包含真实 AppSecret。
- 密钥仅在 ClassIsland 主机本机输入，并由 Windows DPAPI 绑定当前 Windows 用户加密。
- 如果更换 Windows 用户或系统配置文件损坏，原凭证可能无法解密，需要重新输入。
- 当前仍需在 Windows 上运行 ClassIsland 2.x 完成最终运行时验证；没有完成实机验证前，不应视为稳定正式版。
