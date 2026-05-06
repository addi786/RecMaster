using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using RecMaster.Core;
using RecMaster.Models;
using RecMaster.UI.ViewModels;

namespace RecMaster.UI;

public partial class SettingsWindow : Window
{
    public SettingsWindow(RecordingSettings settings)
    {
        InitializeComponent();
        DataContext = new SettingsViewModel(settings, () => Close());
    }
}

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private readonly RecordingSettings _settings;
    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingsViewModel(RecordingSettings settings, Action closeAction)
    {
        _settings = settings;
        CaptureSystemAudio = settings.CaptureSystemAudio;
        CaptureMicrophone = settings.CaptureMicrophone;
        StartHotkey = settings.StartHotkey;
        StopHotkey = settings.StopHotkey;

        Microphones = AudioCaptureService.EnumerateMicrophones()
            .Select(m => new MicDevice(m.Id, m.Name)).ToList();
        SelectedMicrophone = Microphones.FirstOrDefault(m => m.Id == settings.MicrophoneDeviceId)
                             ?? Microphones.FirstOrDefault();

        SaveCommand = new RelayCommand(() =>
        {
            settings.CaptureSystemAudio = CaptureSystemAudio;
            settings.CaptureMicrophone = CaptureMicrophone;
            settings.MicrophoneDeviceId = SelectedMicrophone?.Id;
            settings.StartHotkey = StartHotkey;
            settings.StopHotkey = StopHotkey;
            closeAction();
        });
    }

    public bool CaptureSystemAudio { get; set; }
    public bool CaptureMicrophone { get; set; }
    public string StartHotkey { get; set; }
    public string StopHotkey { get; set; }
    public List<MicDevice> Microphones { get; }
    public MicDevice? SelectedMicrophone { get; set; }
    public ICommand SaveCommand { get; }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public record MicDevice(string Id, string Name);
