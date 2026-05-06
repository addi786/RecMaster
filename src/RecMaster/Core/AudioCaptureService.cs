using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace RecMaster.Core;

/// <summary>
/// Captures system audio (WASAPI loopback) and optionally a microphone,
/// then mixes them into a single PCM stream.
/// </summary>
public sealed class AudioCaptureService : IDisposable
{
    private WasapiLoopbackCapture? _loopback;
    private WasapiCapture? _mic;
    private readonly object _lock = new();
    private bool _disposed;

    // Reflects actual device format after Start(); IEEE Float 32-bit ~48 kHz for loopback
    public WaveFormat CaptureFormat { get; private set; } = new WaveFormat(48000, 32, 2);

    public event Action<byte[], int>? AudioDataAvailable;

    public static List<(string Id, string Name)> EnumerateMicrophones()
    {
        var result = new List<(string, string)>();
        using var enumerator = new MMDeviceEnumerator();
        foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            result.Add((dev.ID, dev.FriendlyName));
        return result;
    }

    public void Start(bool captureSystem, bool captureMic, string? micDeviceId = null)
    {
        if (captureSystem)
        {
            _loopback = new WasapiLoopbackCapture();
            CaptureFormat = _loopback.WaveFormat; // IEEE Float 32-bit, actual device sample rate
            _loopback.DataAvailable += OnLoopbackData;
            _loopback.StartRecording();
        }

        if (captureMic)
        {
            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = micDeviceId is not null
                ? enumerator.GetDevice(micDeviceId)
                : enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);

            _mic = new WasapiCapture(device);
            if (!captureSystem) CaptureFormat = _mic.WaveFormat;
            _mic.DataAvailable += OnMicData;
            _mic.StartRecording();
        }
    }

    public void Stop()
    {
        _loopback?.StopRecording();
        _mic?.StopRecording();
    }

    private void OnLoopbackData(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded == 0) return;
        lock (_lock)
            AudioDataAvailable?.Invoke(e.Buffer, e.BytesRecorded);
    }

    private void OnMicData(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded == 0) return;
        lock (_lock)
            AudioDataAvailable?.Invoke(e.Buffer, e.BytesRecorded);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _loopback?.Dispose();
        _mic?.Dispose();
    }
}
