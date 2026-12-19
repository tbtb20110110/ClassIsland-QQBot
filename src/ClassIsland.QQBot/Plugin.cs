using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.QQBot.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassIsland.QQBot;

[PluginEntrance]
public sealed class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        services.AddSingleton<PluginRuntimeState>();
        services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
        services.AddSingleton<QQAccessTokenClient>();
        services.AddSingleton<QQGatewayClient>();
        services.AddSingleton<QQMessageSender>();
        services.AddHostedService<PluginLifecycleService>();
    }
}

internal sealed class PluginRuntimeState
{
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
}

internal sealed class PluginLifecycleService(
    QQGatewayClient gatewayClient,
    ILogger<PluginLifecycleService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("ClassIsland QQBot plugin runtime started. QQ credentials have not yet been configured.");
        gatewayClient.StatusChanged += (_, status) =>
            logger.LogInformation("QQ Gateway status: {State}; error: {Error}", status.State, status.LastError);
        gatewayClient.EventReceived += (_, message) =>
            logger.LogInformation("QQ Gateway event received: {EventType}, message id: {MessageId}",
                message.EventType, message.MessageId);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await gatewayClient.StopAsync(cancellationToken);
        logger.LogInformation("ClassIsland QQBot plugin runtime stopped.");
    }
}
