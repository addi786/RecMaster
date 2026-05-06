using System.Windows.Input;
using NHotkey;
using NHotkey.Wpf;
using RecMaster.Models;

namespace RecMaster.Services;

public static class HotkeyService
{
    public static void Register(RecordingSettings settings)
    {
        Unregister();

        if (Enum.TryParse<Key>(settings.StartHotkey, out var startKey))
            try { HotkeyManager.Current.AddOrReplace("RecStart", startKey, ModifierKeys.None, OnStart); }
            catch { /* key already claimed by another app; user can remap in Settings */ }

        if (Enum.TryParse<Key>(settings.StopHotkey, out var stopKey))
            try { HotkeyManager.Current.AddOrReplace("RecStop", stopKey, ModifierKeys.None, OnStop); }
            catch { /* key already claimed by another app */ }
    }

    public static void Unregister()
    {
        try { HotkeyManager.Current.Remove("RecStart"); } catch { }
        try { HotkeyManager.Current.Remove("RecStop"); } catch { }
    }

    private static void OnStart(object? sender, HotkeyEventArgs e)
    {
        if (!App.RecordingService.IsRecording)
            App.RecordingService.Start(SettingsService.Load());
        e.Handled = true;
    }

    private static void OnStop(object? sender, HotkeyEventArgs e)
    {
        if (App.RecordingService.IsRecording)
            App.RecordingService.Stop();
        e.Handled = true;
    }
}
