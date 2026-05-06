using System.Windows;
using RecMaster.UI.ViewModels;

namespace RecMaster.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
        Closing += (_, e) =>
        {
            if (App.RecordingService.IsRecording)
                App.RecordingService.Stop();
        };
    }
}
