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
- 课表查询：今日、明日、指定日期、当前课程和下一节课程。\n- USB 摄像头：管理员远程抓拍、开始/停止无音频录像、查询录像状态及最近媒体文件名；录像单次最长 5 分钟。\n- 摄像头操作按 QQ 用户 OpenID 管理员白名单授权。\n- 群聊与私聊回复 API 客户端已实现。

## 配置与权限

在 ClassIsland 2.x 安装插件后，打开设置中的“QQ 机器人”页面，在本机输入 AppID 和 AppSecret 并点击“保存并连接”。不要把 AppSecret 发给任何人，也不要提交到 GitHub。

通知筛选和摄像头管理员 OpenID 白名单可在同一页面配置。摄像头管理员名单必须填写；未授权用户不能执行摄像头指令。媒体保存在插件配置目录下的 `ClassroomMedia/Photos` 和 `ClassroomMedia/Videos`，按日期分目录。当前版本只在本机保存并列出文件名，尚未实现 QQ 文件上传/下载。摄像头使用 Windows USB 摄像头索引 0，需允许 Windows 桌面应用访问摄像头，且设备不能被其他程序独占。

QQ 开放平台必须为机器人开通相应事件权限和 Gateway Intent。GROUP_MESSAGE_CREATE 只有在平台授予普通群消息事件权限时才会收到；没有获批的权限无法由插件绕过。官方平台对主动消息推送有规则和频率限制，本插件不承诺无限制主动群发。

## 构建

仓库 GitHub Actions 使用 Windows runner 和 .NET 10 构建插件并打包 cipx。构建产物在 Actions 对应运行记录的 Artifacts 中下载。

## 安全与限制

- 仓库不包含真实 AppSecret。
- 密钥仅在 ClassIsland 主机本机输入，并由 Windows DPAPI 绑定当前 Windows 用户加密。
- 如果更换 Windows 用户或系统配置文件损坏，原凭证可能无法解密，需要重新输入。
- 摄像头采集仅由管理员指令显式触发，不支持隐蔽持续采集；不录制音频，录像 5 分钟自动停止。\n- 当前仍需在 Windows 上运行 ClassIsland 2.x 完成最终运行时验证；没有完成实机验证前，不应视为稳定正式版。
