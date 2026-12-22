using Microsoft.UI.Xaml;

namespace WinIcons;

public partial class App : Application
{
    private MainWindow? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            Exit();
            return;
        }
        window = new MainWindow();
        window.Activate();

    }
}
