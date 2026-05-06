using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using RecMaster.Services;
using Application = System.Windows.Application;

namespace RecMaster.Services;

/// <summary>
/// Manages the system tray icon, context menu, and tray-click restore behavior.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private bool _disposed;

    public TrayService()
    {
        _icon = new NotifyIcon
        {
            Text = "RecMaster",
            Visible = false,
            Icon = LoadIcon()
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open RecMaster", null, (_, _) => ShowMainWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Start Recording", null, (_, _) => ToggleRecording());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        _icon.ContextMenuStrip = menu;
        _icon.DoubleClick += (_, _) => ShowMainWindow();

        App.RecordingService.RecordingFailed += _ => UpdateTrayIcon(false);
    }

    public void ShowIcon() => _icon.Visible = true;
    public void HideIcon() => _icon.Visible = false;

    public void UpdateTrayIcon(bool isRecording)
    {
        _icon.Text = isRecording ? "RecMaster - Recording..." : "RecMaster";
        _icon.Icon = LoadIcon(isRecording);
    }

    private static void ShowMainWindow()
    {
        var win = Application.Current.MainWindow;
        win?.Show();
        win?.Activate();
    }

    private static void ToggleRecording()
    {
        var svc = App.RecordingService;
        if (svc.IsRecording) svc.Stop();
        else svc.Start(SettingsService.Load());
    }

    private static void ExitApp()
    {
        if (App.RecordingService.IsRecording)
            App.RecordingService.Stop();
        Application.Current.Shutdown();
    }

    private static Icon LoadIcon(bool recording = false)
    {
        // Use a built-in system icon as placeholder until we have a real .ico asset
        var stock = recording ? SystemIcons.Exclamation : SystemIcons.Application;
        return stock;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
    }
}
