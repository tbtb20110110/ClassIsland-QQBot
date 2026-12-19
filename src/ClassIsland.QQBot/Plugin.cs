using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.QQBot.Services;
using ClassIsland.QQBot.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassIsland.QQBot;

[PluginEntrance]
public sealed class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        services.AddSingleton(new QQCredentialStore(PluginConfigFolder));
        services.AddSingleton(new QQNotificationSettingsStore(PluginConfigFolder));
        services.AddSingleton(new QQIdentityStore(PluginConfigFolder));
        services.AddSingleton(new QQAssignmentService(PluginConfigFolder));
        services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
        services.AddSingleton<QQAccessTokenClient>();
        services.AddSingleton<QQGatewayClient>();
        services.AddSingleton<QQMessageSender>();
        services.AddSingleton(new UsbCameraService(PluginConfigFolder));
        services.AddSingleton<QQScheduleService>();
        services.AddHostedService<QQCommandService>();
        services.AddSettingsPage<QQBotSettingsPage>();
        services.AddNotificationProvider<QQNotificationProvider>();
        services.AddHostedService<PluginLifecycleService>();
    }
}

internal sealed class PluginLifecycleService(
    QQCredentialStore credentialStore,
    QQGatewayClient gatewayClient,
    ILogger<PluginLifecycleService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        gatewayClient.StatusChanged += (_, status) =>
            logger.LogInformation("QQ Gateway status: {State}; error: {Error}", status.State, status.LastError);
        gatewayClient.EventReceived += (_, message) =>
            logger.LogInformation("QQ Gateway event received: {EventType}, message id: {MessageId}",
                message.EventType, message.MessageId);

        var credentials = credentialStore.Load();
        if (credentials is not null)
        {
            await gatewayClient.StartAsync(credentials, cancellationToken);
            logger.LogInformation("Saved QQ bot credentials found; Gateway connection started.");
        }
        else
        {
            logger.LogInformation("QQ bot credentials are not configured. Open the QQ Bot settings page.");
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await gatewayClient.StopAsync(cancellationToken);
        logger.LogInformation("ClassIsland QQBot plugin runtime stopped.");
    }
}
