using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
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
        services.AddHostedService<PluginLifecycleService>();
    }
}

internal sealed class PluginRuntimeState
{
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
}

internal sealed class PluginLifecycleService(ILogger<PluginLifecycleService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("ClassIsland QQBot plugin runtime started.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("ClassIsland QQBot plugin runtime stopped.");
        return Task.CompletedTask;
    }
}
