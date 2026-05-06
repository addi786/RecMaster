namespace RecMaster.Models;

public class RecordingSettings
{
    public int MonitorIndex { get; set; } = 0;
    public int Fps { get; set; } = 30;
    public int VideoBitrate { get; set; } = 8_000_000; // 8 Mbps
    public VideoQuality Quality { get; set; } = VideoQuality.High;
    public string OutputFolder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    public string OutputFormat { get; set; } = "mp4";
    public bool CaptureSystemAudio { get; set; } = true;
    public bool CaptureMicrophone { get; set; } = false;
    public string? MicrophoneDeviceId { get; set; }
    public string StartHotkey { get; set; } = "F9";
    public string StopHotkey { get; set; } = "F10";
    public bool MinimizeToTray { get; set; } = true;
}

public enum VideoQuality
{
    Low,
    Medium,
    High,
    Lossless
}
