using Microsoft.UI.Xaml;

namespace Zwiffo.Desktop
{
    public sealed partial class LogWindow : Window
    {
        public LogWindow(string logs)
        {
            this.InitializeComponent();
            LogText.Text = logs;
        }

        private void OnClose(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
