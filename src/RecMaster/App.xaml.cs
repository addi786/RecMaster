using System.IO;
using System.Windows;
using RecMaster.Services;

namespace RecMaster;

public partial class App : System.Windows.Application
{
    public static RecordingService RecordingService { get; } = new();

    private TrayService? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Native DLLs are in Assets/native, copied to output by the csproj
        var ffmpegPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "native");
        Core.FFmpegEncoder.SetFFmpegPath(ffmpegPath);

        _tray = new TrayService();
        _tray.ShowIcon();

        var settings = SettingsService.Load();
        HotkeyService.Register(settings);

        RecordingService.RecordingStopped += _ => _tray.UpdateTrayIcon(false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        HotkeyService.Unregister();
        RecordingService.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }
}
