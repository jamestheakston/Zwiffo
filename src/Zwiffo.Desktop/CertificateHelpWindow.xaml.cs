using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Zwiffo.Desktop;

public sealed partial class CertificateHelpWindow : Window
{
    public CertificateHelpWindow()
    {
        InitializeComponent();
        AppWindow.ResizeClient(new SizeInt32(900, 700));
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
