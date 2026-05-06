using System.IO;
using NAudio.Wave;
using RecMaster.Core;
using RecMaster.Models;

namespace RecMaster.Services;

/// <summary>
/// Orchestrates screen capture + audio capture + FFmpeg encoding.
/// </summary>
public sealed class RecordingService : IDisposable
{
    private ScreenCaptureService? _screen;
    private AudioCaptureService? _audio;
    private FFmpegEncoder? _encoder;
    private CancellationTokenSource? _cts;
    private Task? _captureTask;
    private bool _disposed;

    public bool IsRecording { get; private set; }
    public event Action<Exception>? RecordingFailed;
    public event Action<string>? RecordingStopped; // passes output file path

    public void Start(RecordingSettings settings)
    {
        if (IsRecording) return;
        IsRecording = true;

        _screen = new ScreenCaptureService();
        _screen.Initialize(settings.MonitorIndex);

        _audio = new AudioCaptureService();
        // Start audio first so CaptureFormat reflects the real device format (IEEE Float ~48 kHz)
        _audio.Start(settings.CaptureSystemAudio, settings.CaptureMicrophone, settings.MicrophoneDeviceId);

        var fmt = _audio.CaptureFormat;
        bool isFloat = fmt.Encoding == NAudio.Wave.WaveFormatEncoding.IeeeFloat;

        var outputPath = BuildOutputPath(settings);
        _encoder = new FFmpegEncoder();
        _encoder.Initialize(outputPath,
            _screen.Width, _screen.Height,
            settings.Fps, settings.VideoBitrate, settings.Quality,
            fmt.SampleRate, isFloat);

        // Subscribe after encoder is ready so no callbacks arrive before initialization
        _audio.AudioDataAvailable += OnAudioData;

        _cts = new CancellationTokenSource();
        _captureTask = Task.Run(() => CaptureLoop(_screen, _encoder, settings.Fps, _cts.Token));
    }

    public void Stop()
    {
        if (!IsRecording) return;
        IsRecording = false;

        _cts?.Cancel();
        _audio?.Stop();
        _captureTask?.Wait(5000);

        try { _encoder?.FinalizeOutput(); } catch { /* best effort */ }

        Cleanup();
    }

    private void OnAudioData(byte[] buffer, int count)
    {
        try { _encoder?.EncodeAudioSamples(buffer, count); }
        catch (Exception ex) { RecordingFailed?.Invoke(ex); }
    }

    private static void CaptureLoop(ScreenCaptureService screen,
        FFmpegEncoder encoder, int fps, CancellationToken ct)
    {
        var frameInterval = TimeSpan.FromSeconds(1.0 / fps);
        var frameBuffer = new byte[screen.Width * screen.Height * 4];

        while (!ct.IsCancellationRequested)
        {
            var t0 = DateTime.UtcNow;

            if (screen.TryCapture(frameBuffer))
                encoder.EncodeVideoFrame(frameBuffer);

            var elapsed = DateTime.UtcNow - t0;
            var wait = frameInterval - elapsed;
            if (wait > TimeSpan.Zero)
                Thread.Sleep(wait);
        }
    }

    private static string BuildOutputPath(RecordingSettings s)
    {
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        return Path.Combine(s.OutputFolder, $"Recording_{timestamp}.{s.OutputFormat}");
    }

    private void Cleanup()
    {
        _audio?.Dispose(); _audio = null;
        _screen?.Dispose(); _screen = null;
        _encoder?.Dispose(); _encoder = null;
        _cts?.Dispose(); _cts = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (IsRecording) Stop();
        Cleanup();
    }
}
