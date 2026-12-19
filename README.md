# ClassIsland QQBot

A ClassIsland 2.x plugin that connects a QQ Official Bot to ClassIsland's notification and automation systems.

## Project status

Initial scaffold. The current commit establishes the plugin project, manifest, and CI build. QQ Gateway transport, message handling, settings UI, notification provider, and automation integrations are not implemented yet.

## Planned capabilities

- QQ Official Bot Gateway WebSocket connection and authentication.
- Group @mention commands and private messages, subject to the bot's granted platform permissions.
- Sending replies through the official API and reporting successful outbound messages.
- Message parsing, deduplication, reconnect handling, and diagnostics.
- Native ClassIsland notifications, privacy controls, filters, and automation triggers.

## Build

The project targets .NET 10 and ClassIsland.PluginSdk 2.1.1.1.

    dotnet restore src/ClassIsland.QQBot/ClassIsland.QQBot.csproj
    dotnet publish src/ClassIsland.QQBot/ClassIsland.QQBot.csproj -c Release -p:CreateCipx=true

The .cipx package is produced by the ClassIsland Plugin SDK packaging target.

## Configuration and secrets

Never commit AppSecret, access tokens, or other credentials. Credentials will be entered locally through the plugin settings UI and stored using an appropriate local secret-protection mechanism. GitHub Actions must not contain real bot credentials.

## Compatibility note

The manifest targets ClassIsland plugin API 2.0.0.0. Build success does not replace runtime validation in a Windows ClassIsland host.
