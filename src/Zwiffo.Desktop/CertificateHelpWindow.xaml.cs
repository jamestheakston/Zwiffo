using Microsoft.UI.Xaml;

namespace Zwiffo.Desktop;

public sealed partial class CertificateHelpWindow : Window
{
    public CertificateHelpWindow()
    {
        InitializeComponent();
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
