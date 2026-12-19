using OpenCvSharp;

namespace ClassIsland.QQBot.Services;

/// <summary>
/// USB camera capture for an explicitly authorized classroom documentation workflow.
/// No audio is recorded. Recording has a hard five-minute limit per session.
/// </summary>
public sealed class UsbCameraService : IAsyncDisposable
{
    private static readonly TimeSpan MaxRecordingDuration = TimeSpan.FromMinutes(5);
    private readonly string _root;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _recordingCts;
    private Task? _recordingTask;
    private volatile string? _lastError;
    private volatile string? _activeFile;
    private DateTimeOffset? _recordingStartedAt;

    public UsbCameraService(string configFolder)
    {
        _root = Path.Combine(configFolder, "ClassroomMedia");
        Directory.CreateDirectory(_root);
    }

    public bool IsRecording => _recordingTask is { IsCompleted: false };
    public string RootFolder => _root;

    public async Task<string> CapturePhotoAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsRecording)
                throw new InvalidOperationException("录像进行中，不能同时抓拍。请先停止录像。");

            using var capture = OpenCamera();
            using var frame = new Mat();
            if (!capture.Read(frame) || frame.Empty())
                throw new InvalidOperationException("摄像头已打开，但没有读取到画面。");

            var folder = GetDayFolder("Photos");
            var path = Path.Combine(folder, $"class-{DateTime.Now:yyyyMMdd-HHmmss-fff}.jpg");
            if (!Cv2.ImWrite(path, frame))
                throw new IOException("照片写入失败。");
            _lastError = null;
            return path;
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            throw;
        }
        finally { _gate.Release(); }
    }

    public async Task<string> StartRecordingAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsRecording)
                throw new InvalidOperationException("当前已经在录像。");

            var folder = GetDayFolder("Videos");
            var path = Path.Combine(folder, $"class-{DateTime.Now:yyyyMMdd-HHmmss}.mp4");
            _recordingCts?.Dispose();
            _recordingCts = new CancellationTokenSource(MaxRecordingDuration);
            _activeFile = path;
            _recordingStartedAt = DateTimeOffset.Now;
            _lastError = null;
            _recordingTask = Task.Run(() => RecordLoopAsync(path, _recordingCts.Token), CancellationToken.None);
            return path;
        }
        finally { _gate.Release(); }
    }

    public async Task<string?> StopRecordingAsync(CancellationToken cancellationToken = default)
    {
        Task? task;
        string? path;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            task = _recordingTask;
            path = _activeFile;
            _recordingCts?.Cancel();
        }
        finally { _gate.Release(); }

        if (task is not null)
        {
            try { await task.WaitAsync(cancellationToken); }
            catch (OperationCanceledException) { }
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            _recordingTask = null;
            _recordingCts?.Dispose();
            _recordingCts = null;
            _activeFile = null;
            _recordingStartedAt = null;
        }
        finally { _gate.Release(); }
        return path;
    }

    public string GetStatus()
    {
        if (IsRecording)
        {
            var elapsed = _recordingStartedAt is null ? TimeSpan.Zero : DateTimeOffset.Now - _recordingStartedAt.Value;
            return $"录像中；已录制 {elapsed:mm\\:ss}；最长 05:00；文件：{_activeFile}";
        }
        return string.IsNullOrWhiteSpace(_lastError)
            ? $"摄像头空闲；媒体目录：{_root}"
            : $"摄像头空闲；上次错误：{_lastError}";
    }

    public IReadOnlyList<string> ListRecentFiles(string category, int limit = 10)
    {
        var folder = Path.Combine(_root, category == "视频" ? "Videos" : "Photos");
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, category == "视频" ? "*.mp4" : "*.jpg", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Take(Math.Clamp(limit, 1, 20))
            .ToArray();
    }

    private async Task RecordLoopAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var capture = OpenCamera();
            using var firstFrame = new Mat();
            if (!capture.Read(firstFrame) || firstFrame.Empty())
                throw new InvalidOperationException("摄像头没有输出视频帧。");

            var width = firstFrame.Width;
            var height = firstFrame.Height;
            using var writer = new VideoWriter(path, FourCC.MP4V, 20, new Size(width, height));
            if (!writer.IsOpened())
                throw new InvalidOperationException("无法创建 MP4 录像文件。");

            writer.Write(firstFrame);
            using var frame = new Mat();
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (!capture.Read(frame) || frame.Empty())
                    continue;
                writer.Write(frame);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _lastError = ex.Message;
        }
    }

    private static VideoCapture OpenCamera()
    {
        var capture = new VideoCapture(0, VideoCaptureAPIs.DSHOW);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            capture = new VideoCapture(0, VideoCaptureAPIs.MSMF);
        }
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new InvalidOperationException("未能打开 USB 摄像头。请检查摄像头连接、Windows 隐私权限及是否被其他程序占用。");
        }
        return capture;
    }

    private string GetDayFolder(string category)
    {
        var folder = Path.Combine(_root, category, DateTime.Now.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    public async ValueTask DisposeAsync()
    {
        try { await StopRecordingAsync(); } catch { }
        _gate.Dispose();
    }
}
