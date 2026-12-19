using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClassIsland.QQBot.Models;
using Microsoft.Extensions.Logging;

namespace ClassIsland.QQBot.Services;

/// <summary>
/// Minimal QQ Bot Gateway v2 transport. Message permissions and intents remain controlled by the QQ platform.
/// </summary>
public sealed class QQGatewayClient(
    QQAccessTokenClient tokenClient,
    HttpClient httpClient,
    ILogger<QQGatewayClient> logger) : IAsyncDisposable
{
    private const int OpDispatch = 0;
    private const int OpHeartbeat = 1;
    private const int OpIdentify = 2;
    private const int OpResume = 6;
    private const int OpReconnect = 7;
    private const int OpInvalidSession = 9;
    private const int OpHello = 10;
    private const int OpHeartbeatAck = 11;
    private const long GroupAndC2CIntent = 1L << 25;

    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _runCts;
    private Task? _runTask;
    private string? _sessionId;
    private string? _resumeGatewayUrl;
    private int? _sequence;
    private volatile bool _heartbeatAcked;
    private volatile bool _connected;
    private DateTimeOffset? _connectedAt;
    private string? _lastError;

    public event Action<object?, QQGatewayEvent>? EventReceived;
    public event Action<object?, QQGatewayStatus>? StatusChanged;

    public QQGatewayStatus Status => new(_connected, _connected ? "Connected" : "Disconnected", _connectedAt, _lastError);

    public async Task StartAsync(QQBotCredentials credentials, CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken);
        try
        {
            if (_runTask is { IsCompleted: false })
                return;

            _runCts?.Dispose();
            _runCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _runTask = RunAsync(credentials, _runCts.Token);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken);
        try
        {
            _runCts?.Cancel();
            if (_runTask is not null)
            {
                try { await _runTask.WaitAsync(cancellationToken); }
                catch (OperationCanceledException) { }
            }
            await CloseSocketAsync();
            SetStatus(false, null);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    private async Task RunAsync(QQBotCredentials credentials, CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromSeconds(2);
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var accessToken = await tokenClient.GetAccessTokenAsync(credentials, cancellationToken);
                var gatewayUrl = _resumeGatewayUrl ?? await GetGatewayUrlAsync(accessToken, cancellationToken);
                await ConnectSessionAsync(gatewayUrl, accessToken, cancellationToken);
                delay = TimeSpan.FromSeconds(2);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                logger.LogWarning(ex, "QQ Gateway connection failed; reconnecting.");
                SetStatus(false, ex.Message);
                try { await Task.Delay(delay, cancellationToken); }
                catch (OperationCanceledException) { break; }
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 60));
            }
        }
    }

    private async Task<string> GetGatewayUrlAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.sgroup.qq.com/gateway");
        request.Headers.Authorization = new("QQBot", accessToken);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return json.RootElement.GetProperty("url").GetString()
            ?? throw new InvalidOperationException("QQ Gateway response did not contain url.");
    }

    private async Task ConnectSessionAsync(string gatewayUrl, string accessToken, CancellationToken cancellationToken)
    {
        await CloseSocketAsync();
        _socket = new ClientWebSocket();
        _socket.Options.KeepAliveInterval = Timeout.InfiniteTimeSpan;
        await _socket.ConnectAsync(new Uri(gatewayUrl), cancellationToken);

        var hello = await ReceiveJsonAsync(_socket, cancellationToken);
        if (hello.RootElement.GetProperty("op").GetInt32() != OpHello)
            throw new InvalidOperationException("QQ Gateway did not send HELLO.");

        var heartbeatInterval = hello.RootElement.GetProperty("d").GetProperty("heartbeat_interval").GetInt32();
        using var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var heartbeatTask = HeartbeatLoopAsync(heartbeatInterval, heartbeatCts.Token);

        try
        {
            if (!string.IsNullOrWhiteSpace(_sessionId) && !string.IsNullOrWhiteSpace(_resumeGatewayUrl))
                await SendResumeAsync(accessToken, cancellationToken);
            else
                await SendIdentifyAsync(accessToken, cancellationToken);

            while (!cancellationToken.IsCancellationRequested && _socket.State == WebSocketState.Open)
            {
                using var payload = await ReceiveJsonAsync(_socket, cancellationToken);
                var op = payload.RootElement.GetProperty("op").GetInt32();
                switch (op)
                {
                    case OpDispatch:
                        if (payload.RootElement.TryGetProperty("s", out var sequence) && sequence.ValueKind == JsonValueKind.Number)
                            _sequence = sequence.GetInt32();
                        await HandleDispatchAsync(payload, cancellationToken);
                        break;
                    case OpHeartbeatAck:
                        _heartbeatAcked = true;
                        break;
                    case OpReconnect:
                        throw new WebSocketException("Gateway requested reconnect.");
                    case OpInvalidSession:
                        _sessionId = null;
                        _resumeGatewayUrl = null;
                        _sequence = null;
                        throw new WebSocketException("Gateway invalidated the session.");
                }
            }
        }
        finally
        {
            heartbeatCts.Cancel();
            try { await heartbeatTask; } catch (OperationCanceledException) { }
        }
    }

    private async Task SendIdentifyAsync(string accessToken, CancellationToken cancellationToken)
    {
        await SendJsonAsync(new
        {
            op = OpIdentify,
            d = new
            {
                token = $"QQBot {accessToken}",
                intents = GroupAndC2CIntent,
                shard = new[] { 0, 1 },
                properties = new { os = Environment.OSVersion.Platform.ToString(), browser = "ClassIslandQQBot", device = "ClassIslandQQBot" }
            }
        }, cancellationToken);
    }

    private async Task SendResumeAsync(string accessToken, CancellationToken cancellationToken)
    {
        await SendJsonAsync(new
        {
            op = OpResume,
            d = new { token = $"QQBot {accessToken}", session_id = _sessionId, seq = _sequence }
        }, cancellationToken);
    }

    private async Task HeartbeatLoopAsync(int intervalMs, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(Math.Max(intervalMs, 1000)));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (!_heartbeatAcked && _connected)
            {
                _socket?.Abort();
                throw new WebSocketException("QQ Gateway heartbeat acknowledgement timed out.");
            }

            _heartbeatAcked = false;
            await SendJsonAsync(new { op = OpHeartbeat, d = _sequence }, cancellationToken);
        }
    }

    private async Task HandleDispatchAsync(JsonDocument payload, CancellationToken cancellationToken)
    {
        var root = payload.RootElement;
        var eventType = root.GetProperty("t").GetString() ?? string.Empty;
        var data = root.GetProperty("d");

        if (eventType == "READY")
        {
            _sessionId = data.TryGetProperty("session_id", out var sid) ? sid.GetString() : null;
            _resumeGatewayUrl = data.TryGetProperty("resume_gateway_url", out var resume) ? resume.GetString() : null;
            _connectedAt = DateTimeOffset.UtcNow;
            SetStatus(true, null);
            return;
        }

        if (eventType == "RESUMED")
        {
            _connectedAt = DateTimeOffset.UtcNow;
            SetStatus(true, null);
            return;
        }

        if (eventType is not ("GROUP_AT_MESSAGE_CREATE" or "GROUP_MESSAGE_CREATE" or "C2C_MESSAGE_CREATE"))
            return;

        var content = data.TryGetProperty("content", out var contentElement) ? contentElement.GetString() : null;
        var messageId = data.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        var groupOpenId = data.TryGetProperty("group_openid", out var groupElement) ? groupElement.GetString() : null;
        var author = data.TryGetProperty("author", out var authorElement) ? authorElement : default;
        var userOpenId = author.ValueKind == JsonValueKind.Object && author.TryGetProperty("member_openid", out var member)
            ? member.GetString()
            : author.ValueKind == JsonValueKind.Object && author.TryGetProperty("user_openid", out var user)
                ? user.GetString()
                : null;

        var eventId = root.TryGetProperty("id", out var eventIdElement) ? eventIdElement.GetString() : messageId;
        var item = new QQGatewayEvent(eventType, eventId ?? Guid.NewGuid().ToString("N"), messageId, content, groupOpenId, userOpenId, DateTimeOffset.UtcNow, root.GetRawText());
        EventReceived?.Invoke(this, item);
        await Task.CompletedTask;
    }

    private async Task SendJsonAsync(object payload, CancellationToken cancellationToken)
    {
        if (_socket?.State != WebSocketState.Open)
            throw new WebSocketException("QQ Gateway websocket is not open.");

        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        await _socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
    }

    private static async Task<JsonDocument> ReceiveJsonAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[16 * 1024];
        using var stream = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
                throw new WebSocketException("QQ Gateway closed the websocket.");
            stream.Write(buffer, 0, result.Count);
            if (stream.Length > 4 * 1024 * 1024)
                throw new InvalidDataException("QQ Gateway payload exceeded 4 MiB.");
        } while (!result.EndOfMessage);

        return JsonDocument.Parse(stream.ToArray());
    }

    private void SetStatus(bool connected, string? error)
    {
        _connected = connected;
        _lastError = error;
        StatusChanged?.Invoke(this, Status);
    }

    private async Task CloseSocketAsync()
    {
        if (_socket is null)
            return;
        try
        {
            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Plugin stopping/reconnecting", CancellationToken.None);
        }
        catch { }
        _socket.Dispose();
        _socket = null;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _runCts?.Dispose();
        _lifecycle.Dispose();
    }
}
