using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System;

namespace Zwiffo.Desktop
{
    public sealed partial class WebViewWindow : Window
    {
        private WebView2? _webView;

        public WebViewWindow(string? initialUrl = null)
        {
            this.InitializeComponent();
            this.Closed += (s, e) => Cleanup();

            InitializeWebView(initialUrl);
        }

        private async void InitializeWebView(string? initialUrl)
        {
            try
            {
                _webView = new WebView2();
                WebViewContainer.Child = _webView;

                await _webView.EnsureCoreWebView2Async();
                _webView.CoreWebView2.NavigationCompleted += OnNavigationCompleted;

                if (!string.IsNullOrEmpty(initialUrl))
                {
                    UrlBar.Text = initialUrl;
                    _webView.CoreWebView2.Navigate(initialUrl);
                }
                else
                {
                    _webView.CoreWebView2.Navigate(UrlBar.Text);
                }
            }
            catch (Exception ex)
            {
                UrlBar.Text = $"Error: {ex.Message}";
            }
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            UrlBar.Text = _webView?.CoreWebView2?.Source ?? UrlBar.Text;
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            if (_webView?.CoreWebView2?.CanGoBack == true)
            {
                _webView.CoreWebView2.GoBack();
            }
        }

        private void OnForward(object sender, RoutedEventArgs e)
        {
            if (_webView?.CoreWebView2?.CanGoForward == true)
            {
                _webView.CoreWebView2.GoForward();
            }
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            _webView?.CoreWebView2?.Reload();
        }

        private void OnUrlKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                var url = UrlBar.Text.Trim();
                if (!string.IsNullOrEmpty(url))
                {
                    if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                    {
                        url = "https://" + url;
                    }
                    _webView?.CoreWebView2?.Navigate(url);
                }
            }
        }

        private void Cleanup()
        {
            if (_webView != null)
            {
                _webView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
                WebViewContainer.Child = null;
                _webView = null;
            }
        }
    }
}
