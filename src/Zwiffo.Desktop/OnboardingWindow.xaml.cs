using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Threading.Tasks;
using Windows.Graphics;
using WinRT.Interop;

namespace Zwiffo.Desktop;

public sealed partial class OnboardingWindow : Window
{
    private int _currentStep = 0;
    private readonly int _totalSteps = 4;
    private TaskCompletionSource<bool>? _completionSource;

    public OnboardingWindow()
    {
        InitializeComponent();
        AppWindow.ResizeClient(new SizeInt32(800, 600));
        UpdateUI();
        Closed += OnClosed;
    }

    public Task<bool> ShowAsync()
    {
        _completionSource = new TaskCompletionSource<bool>();
        Activate();
        return _completionSource.Task;
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _completionSource?.TrySetResult(false);
    }

    private void UpdateUI()
    {
        // Update screens visibility
        WelcomeScreen.Visibility = _currentStep == 0 ? Visibility.Visible : Visibility.Collapsed;
        HowItWorksScreen.Visibility = _currentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        SecurityScreen.Visibility = _currentStep == 2 ? Visibility.Visible : Visibility.Collapsed;
        GettingStartedScreen.Visibility = _currentStep == 3 ? Visibility.Visible : Visibility.Collapsed;

        // Update progress indicators
        var accentBrush = Application.Current.Resources["AccentFillColorDefaultBrush"] as SolidColorBrush;
        var disabledBrush = Application.Current.Resources["TextFillColorDisabledBrush"] as SolidColorBrush;

        Progress1.Fill = _currentStep >= 0 ? accentBrush : disabledBrush;
        Progress2.Fill = _currentStep >= 1 ? accentBrush : disabledBrush;
        Progress3.Fill = _currentStep >= 2 ? accentBrush : disabledBrush;
        Progress4.Fill = _currentStep >= 3 ? accentBrush : disabledBrush;

        // Update buttons
        BackButton.IsEnabled = _currentStep > 0;
        NextButton.Visibility = _currentStep < _totalSteps - 1 ? Visibility.Visible : Visibility.Collapsed;
        FinishButton.Visibility = _currentStep == _totalSteps - 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnNext(object sender, RoutedEventArgs e)
    {
        if (_currentStep < _totalSteps - 1)
        {
            _currentStep++;
            UpdateUI();
        }
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (_currentStep > 0)
        {
            _currentStep--;
            UpdateUI();
        }
    }

    private void OnFinish(object sender, RoutedEventArgs e)
    {
        // Mark onboarding as complete
        try
        {
            var localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;
            localSettings.Values["OnboardingCompleted"] = true;
        }
        catch
        {
            // ApplicationData not available in unpackaged mode, use file-based storage
            var onboardingFile = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Zwiffo",
                "onboarding.txt"
            );
            var dir = System.IO.Path.GetDirectoryName(onboardingFile);
            if (dir != null && !System.IO.Directory.Exists(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
            }
            System.IO.File.WriteAllText(onboardingFile, "completed");
        }

        _completionSource?.TrySetResult(true);
        Close();
    }

    private void OnShowCertificateHelp(object sender, RoutedEventArgs e)
    {
        var helpWindow = new CertificateHelpWindow();
        helpWindow.Activate();
    }
}
