using System.IO;
using System.Text.Json;
using RecMaster.Models;

namespace RecMaster.Services;

public static class SettingsService
{
    private static readonly string Path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RecMaster", "settings.json");

    public static RecordingSettings Load()
    {
        try
        {
            if (File.Exists(Path))
            {
                var json = File.ReadAllText(Path);
                return JsonSerializer.Deserialize<RecordingSettings>(json) ?? new();
            }
        }
        catch { /* return defaults on any error */ }
        return new RecordingSettings();
    }

    public static void Save(RecordingSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path, JsonSerializer.Serialize(settings,
            new JsonSerializerOptions { WriteIndented = true }));
    }
}
