using Microsoft.UI.Xaml;

namespace Zwiffo.Desktop;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }

    private static Window? _window;
    public static Window? MainWindow => _window;
}
