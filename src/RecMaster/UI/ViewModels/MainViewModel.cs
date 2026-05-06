using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Timers;
using System.Windows.Forms;
using RecMaster.Core;
using RecMaster.Models;
using RecMaster.Services;
using WpfApp = System.Windows.Application;
using Timer = System.Timers.Timer;

namespace RecMaster.UI.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly RecordingSettings _settings = SettingsService.Load();
    private readonly Timer _elapsedTimer = new(1000);
    private DateTime _recordingStart;
    private bool _disposed;

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel()
    {
        Monitors = ScreenCaptureService.EnumerateMonitors();
        SelectedMonitor = Monitors.ElementAtOrDefault(_settings.MonitorIndex) ?? Monitors.First();

        Formats = ["mp4", "mkv"];
        SelectedFormat = _settings.OutputFormat;

        QualityOptions = Enum.GetValues<VideoQuality>().Cast<VideoQuality>().ToList();
        SelectedQuality = _settings.Quality;

        FpsOptions = [30, 60];
        SelectedFps = _settings.Fps;

        OutputFolder = _settings.OutputFolder;

        ToggleRecordingCommand = new RelayCommand(ToggleRecording);
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        BrowseOutputFolderCommand = new RelayCommand(BrowseOutputFolder);
        MinimizeToTrayCommand = new RelayCommand(() => WpfApp.Current.MainWindow!.Hide());

        App.RecordingService.RecordingFailed += OnRecordingFailed;

        _elapsedTimer.Elapsed += OnTimerTick;
    }

    // --- Bindable properties ---

    public List<MonitorInfo> Monitors { get; }
    public List<string> Formats { get; }
    public List<VideoQuality> QualityOptions { get; }
    public List<int> FpsOptions { get; }

    private MonitorInfo _selectedMonitor = null!;
    public MonitorInfo SelectedMonitor
    {
        get => _selectedMonitor;
        set { _selectedMonitor = value; _settings.MonitorIndex = value.Index; OnPropertyChanged(); }
    }

    private string _selectedFormat = "mp4";
    public string SelectedFormat
    {
        get => _selectedFormat;
        set { _selectedFormat = value; _settings.OutputFormat = value; OnPropertyChanged(); }
    }

    private VideoQuality _selectedQuality;
    public VideoQuality SelectedQuality
    {
        get => _selectedQuality;
        set { _selectedQuality = value; _settings.Quality = value; OnPropertyChanged(); }
    }

    private int _selectedFps;
    public int SelectedFps
    {
        get => _selectedFps;
        set { _selectedFps = value; _settings.Fps = value; OnPropertyChanged(); }
    }

    private string _outputFolder = "";
    public string OutputFolder
    {
        get => _outputFolder;
        set { _outputFolder = value; _settings.OutputFolder = value; OnPropertyChanged(); }
    }

    private string _statusMessage = "Ready";
    public string StatusMessage
    {
        get => _statusMessage;
        set { _statusMessage = value; OnPropertyChanged(); }
    }

    private string _elapsedTime = "";
    public string ElapsedTime
    {
        get => _elapsedTime;
        set { _elapsedTime = value; OnPropertyChanged(); }
    }

    public string RecordButtonLabel => App.RecordingService.IsRecording ? "Stop (F10)" : "Record (F9)";
    public bool IsRecording => App.RecordingService.IsRecording;

    // --- Commands ---

    public RelayCommand ToggleRecordingCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }
    public RelayCommand BrowseOutputFolderCommand { get; }
    public RelayCommand MinimizeToTrayCommand { get; }

    // --- Actions ---

    private void ToggleRecording()
    {
        if (App.RecordingService.IsRecording)
        {
            App.RecordingService.Stop();
            _elapsedTimer.Stop();
            StatusMessage = "Recording saved.";
            ElapsedTime = "";
        }
        else
        {
            try
            {
                App.RecordingService.Start(_settings);
                _recordingStart = DateTime.Now;
                _elapsedTimer.Start();
                StatusMessage = "Recording...";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
        }
        OnPropertyChanged(nameof(RecordButtonLabel));
        OnPropertyChanged(nameof(IsRecording));
    }

    private void OnTimerTick(object? sender, ElapsedEventArgs e)
    {
        var elapsed = DateTime.Now - _recordingStart;
        WpfApp.Current.Dispatcher.Invoke(() =>
            ElapsedTime = elapsed.ToString(@"hh\:mm\:ss"));
    }

    private void OpenSettings()
    {
        var dlg = new SettingsWindow(_settings);
        dlg.ShowDialog();
        SettingsService.Save(_settings);
        // Refresh bindings
        OutputFolder = _settings.OutputFolder;
        SelectedQuality = _settings.Quality;
        SelectedFps = _settings.Fps;
    }

    private void BrowseOutputFolder()
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = OutputFolder };
        if (dlg.ShowDialog() == DialogResult.OK)
            OutputFolder = dlg.SelectedPath;
    }

    private void OnRecordingFailed(Exception ex)
    {
        WpfApp.Current.Dispatcher.Invoke(() =>
        {
            _elapsedTimer.Stop();
            StatusMessage = $"Recording failed: {ex.Message}";
            ElapsedTime = "";
            OnPropertyChanged(nameof(RecordButtonLabel));
            OnPropertyChanged(nameof(IsRecording));
        });
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _elapsedTimer.Dispose();
    }
}
