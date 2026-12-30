using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using QRCoder;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using Windows.Storage.Pickers;
using WinRT;
using Zwiffo.Server.Services;
using Zwiffo.Server.Controllers;
using Microsoft.UI.Dispatching;
using Microsoft.AspNetCore.SignalR.Client;

namespace Zwiffo.Desktop;

public sealed partial class MainWindow : Window
{
    private readonly List<SharedFile> _sharedFiles = new();
    private readonly List<PendingDeviceViewModel> _pendingDevices = new();
    private readonly List<ConnectedDeviceViewModel> _connectedDevices = new();
    private string? _pairingToken;
    private IHost? _webHost;
    private SessionService? _sessionService;
    private System.Threading.Timer? _refreshTimer;
    private HubConnection? _hubConnection;

    public MainWindow()
    {
        InitializeComponent();
        Closed += OnClosed;
        AddressText.Text = "MainWindow loaded";

        // Load AutoOpenLogs setting
        Windows.Storage.ApplicationData? localSettings = null;
        try
        {
            localSettings = Windows.Storage.ApplicationData.Current;
        }
        catch
        {
            // ApplicationData not available in unpackaged mode
        }

        if (localSettings != null)
        {
            var autoOpenLogs = localSettings.LocalSettings.Values["AutoOpenLogs"] as bool? == true;
            // Note: Can't set XAML element here due to XAML compilation issue
            // The setting will be checked at runtime instead
        }

        _ = InitializeAsync();
    }

    private void OnCopyAddress(object sender, RoutedEventArgs e)
    {
        var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
        dataPackage.SetText(AddressText.Text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);

        // Show checkmark briefly
        var originalText = CopyButtonText.Text;
        CopyButtonText.Text = "✓";
        Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(CopyButton, "Copied!");

        var timer = new System.Threading.Timer(_ =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                CopyButtonText.Text = originalText;
                Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(CopyButton, "Copy");
            });
        }, null, 1000, System.Threading.Timeout.Infinite);
    }

    private void OnOpenFirewallSettings(object sender, RoutedEventArgs e)
    {
        var process = new System.Diagnostics.Process();
        process.StartInfo.FileName = "control";
        process.StartInfo.Arguments = "firewall.cpl";
        process.Start();
    }

    private void OnTabFile(object sender, RoutedEventArgs e)
    {
        PanelFile.Visibility = Visibility.Visible;
        PanelView.Visibility = Visibility.Collapsed;
        PanelDeveloper.Visibility = Visibility.Collapsed;
        PanelHelp.Visibility = Visibility.Collapsed;
    }

    private void OnTabView(object sender, RoutedEventArgs e)
    {
        PanelFile.Visibility = Visibility.Collapsed;
        PanelView.Visibility = Visibility.Visible;
        PanelDeveloper.Visibility = Visibility.Collapsed;
        PanelHelp.Visibility = Visibility.Collapsed;
    }

    private void OnTabDeveloper(object sender, RoutedEventArgs e)
    {
        PanelFile.Visibility = Visibility.Collapsed;
        PanelView.Visibility = Visibility.Collapsed;
        PanelDeveloper.Visibility = Visibility.Visible;
        PanelHelp.Visibility = Visibility.Collapsed;

        // Load current setting
        Windows.Storage.ApplicationData? localSettings = null;
        try
        {
            localSettings = Windows.Storage.ApplicationData.Current;
        }
        catch
        {
            // ApplicationData not available in unpackaged mode
        }

        if (localSettings != null)
        {
            AutoOpenLogsCheckBox.IsChecked = localSettings.LocalSettings.Values["AutoOpenLogs"] as bool? == true;
        }
    }

    private void OnTabHelp(object sender, RoutedEventArgs e)
    {
        PanelFile.Visibility = Visibility.Collapsed;
        PanelView.Visibility = Visibility.Collapsed;
        PanelDeveloper.Visibility = Visibility.Collapsed;
        PanelHelp.Visibility = Visibility.Visible;
    }

    private void OnAutoOpenLogsCheckBox(object sender, RoutedEventArgs e)
    {
        Windows.Storage.ApplicationData? localSettings = null;
        try
        {
            localSettings = Windows.Storage.ApplicationData.Current;
        }
        catch
        {
            // ApplicationData not available in unpackaged mode
            return;
        }

        if (localSettings != null)
        {
            localSettings.LocalSettings.Values["AutoOpenLogs"] = AutoOpenLogsCheckBox.IsChecked;
        }
    }

    private void OnExit(object sender, RoutedEventArgs e)
    {
        Application.Current.Exit();
    }

    private void OnOpenWebView(object sender, RoutedEventArgs e)
    {
        var localIp = GetLocalIpAddress();
        var url = $"https://{localIp}:5001";
        var webViewWindow = new WebViewWindow(url);
        webViewWindow.Activate();
    }

    private void OnViewLogs(object? sender, RoutedEventArgs? e)
    {
        var logs = Zwiffo.Server.ServerLogs.Logs ?? "No logs available";
        var logWindow = new LogWindow(logs);
        logWindow.Activate();
    }



    private void OnClearSettingsAndRestart(object sender, RoutedEventArgs e)
    {
        Windows.Storage.ApplicationData? localSettings = null;
        try
        {
            localSettings = Windows.Storage.ApplicationData.Current;
        }
        catch
        {
            // ApplicationData not available in unpackaged mode, clear file-based storage
            var onboardingFile = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Zwiffo",
                "onboarding.txt"
            );
            try
            {
                if (System.IO.File.Exists(onboardingFile))
                {
                    System.IO.File.Delete(onboardingFile);
                }
            }
            catch { }

            // Restart the app
            var currentExe = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(currentExe))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = currentExe,
                    UseShellExecute = true
                });
            }
            Application.Current.Exit();
            return;
        }

        if (localSettings != null)
        {
            localSettings.LocalSettings.Values.Clear();
        }

        // Restart the app
        var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
        if (!string.IsNullOrEmpty(exePath))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true
            });
        }
        Application.Current.Exit();
    }

    private async Task InitializeAsync()
    {
        try
        {
            AddressText.Text = "Starting initialization...";

            // Check if onboarding is needed
            Windows.Storage.ApplicationData? localSettings = null;
            try
            {
                localSettings = Windows.Storage.ApplicationData.Current;
            }
            catch
            {
                // ApplicationData not available in unpackaged mode, skip onboarding check
            }

            bool onboardingCompleted = false;
            if (localSettings != null)
            {
                onboardingCompleted = localSettings.LocalSettings.Values["OnboardingCompleted"] as bool? == true;
            }
            else
            {
                // Check file-based storage for unpackaged mode
                var onboardingFile = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Zwiffo",
                    "onboarding.txt"
                );
                try
                {
                    onboardingCompleted = System.IO.File.Exists(onboardingFile);
                }
                catch
                {
                    onboardingCompleted = false;
                }
            }

            // Uncomment to force onboarding to show for testing
            // onboardingCompleted = false;

            if (!onboardingCompleted)
            {
                AddressText.Text = "Showing onboarding...";
                var onboardingWindow = new OnboardingWindow();
                _ = onboardingWindow.ShowAsync();
            }

            AddressText.Text = "Starting server (click Allow on firewall prompt)...";
            // Start the server
            await StartServerAsync();

            AddressText.Text = "Generating QR...";
            // Generate QR code
            await GenerateQrCode();

            // Auto-open log window if enabled
            if (localSettings != null)
            {
                var autoOpenLogs = localSettings.LocalSettings.Values["AutoOpenLogs"] as bool? == true;
                if (autoOpenLogs)
                {
                    OnViewLogs(null, null!);
                }
            }
        }
        catch (Exception ex)
        {
            AddressText.Text = $"Init error: {ex.Message}\n{ex.StackTrace}";
        }
    }

    private async Task StartServerAsync()
    {
        try
        {
            AddressText.Text = "Configuring server...";

            // Set custom web root path
            var webAppPath = System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (!System.IO.Directory.Exists(webAppPath))
            {
                // Fallback to development path
                webAppPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "..", "Zwiffo.Web", "dist");
            }

            // Build log string
            var logBuilder = new System.Text.StringBuilder();
            logBuilder.AppendLine($"Web root path: {webAppPath}");
            logBuilder.AppendLine($"Directory exists: {System.IO.Directory.Exists(webAppPath)}");
            if (System.IO.Directory.Exists(webAppPath))
            {
                logBuilder.AppendLine($"Files in web root: {string.Join(", ", System.IO.Directory.GetFiles(webAppPath))}");
                var files = System.IO.Directory.GetFiles(webAppPath);
                foreach (var file in files)
                {
                    logBuilder.AppendLine($"  - {System.IO.Path.GetFileName(file)}");
                }
            }
            Zwiffo.Server.ServerLogs.Logs = logBuilder.ToString();

            var builder = Host.CreateDefaultBuilder()
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseWebRoot(webAppPath);
                    webBuilder.UseKestrel(options =>
                    {
                        var certService = new CertificateService();
                        var certificate = certService.GetOrCreateCertificate();

                        options.ListenAnyIP(5001, listenOptions =>
                        {
                            listenOptions.UseHttps(httpsOptions =>
                            {
                                httpsOptions.ServerCertificate = certificate;
                                httpsOptions.ClientCertificateMode = ClientCertificateMode.NoCertificate;
                            });
                        });
                    })
                    .ConfigureServices(services =>
                    {
                        services.AddSingleton<CertificateService>();
                        services.AddSingleton<SessionService>();
                        services.AddSingleton<FileTransferService>();
                        services.AddSignalR();
                        services.AddControllers();
                    })
                    .Configure(app =>
                    {
                        app.UseHttpsRedirection();
                        app.UseStaticFiles();
                        app.UseRouting();
                        app.UseAuthorization();
                        app.UseEndpoints(endpoints =>
                        {
                            endpoints.MapHub<TransferHub>("/hub");
                            endpoints.MapControllers();
                            endpoints.MapFallbackToFile("index.html");
                        });
                    });
                });

        AddressText.Text = "Building host...";
        _webHost = builder.Build();

        AddressText.Text = "Starting server...";
        await _webHost.StartAsync();

        AddressText.Text = "Server started";
        _sessionService = _webHost.Services.GetRequiredService<SessionService>();

        // Start refresh timer for device lists
        _refreshTimer = new System.Threading.Timer(RefreshDeviceLists, null, TimeSpan.Zero, TimeSpan.FromSeconds(2));

        // Connect to SignalR hub to listen for pairing requests
        await ConnectToSignalRHub();
        }
        catch (Exception ex)
        {
            AddressText.Text = $"Server error: {ex.Message}\n{ex.StackTrace}";
        }
    }

    private async Task ConnectToSignalRHub()
    {
        _hubConnection = new HubConnectionBuilder()
            .WithUrl("https://localhost:5001/hub", options =>
            {
                options.HttpMessageHandlerFactory = _ => new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = (_, _, _, _) => true
                };
            })
            .Build();

        _hubConnection.On<dynamic>("PairingRequested", (request) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                // Add to pending devices
                _pendingDevices.Add(new PendingDeviceViewModel
                {
                    Token = request.token.ToString(),
                    DeviceName = request.deviceName.ToString(),
                    Time = DateTime.Now.ToString("HH:mm:ss")
                });

                PendingDevicesList.ItemsSource = null;
                PendingDevicesList.ItemsSource = _pendingDevices;
            });
        });

        await _hubConnection.StartAsync();
    }

    private void RefreshDeviceLists(object? state)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_sessionService == null) return;

            // Update connected devices
            var sessions = _sessionService.GetAllSessions().ToList();
            _connectedDevices.Clear();
            foreach (var session in sessions)
            {
                _connectedDevices.Add(new ConnectedDeviceViewModel
                {
                    SessionId = session.SessionId,
                    DeviceName = session.DeviceName,
                    ConnectedAt = session.CreatedAt.ToString("HH:mm:ss")
                });
            }

            ConnectedDevicesList.ItemsSource = null;
            ConnectedDevicesList.ItemsSource = _connectedDevices;
        });
    }

    private async Task GenerateQrCode()
    {
        try
        {
            var localIp = GetLocalIpAddress();
            AddressText.Text = $"Generating QR for {localIp}:5001...";

            // Create pairing token through SessionService
            if (_sessionService != null)
            {
                _pairingToken = _sessionService.CreatePairingToken();
            }
            else
            {
                _pairingToken = Guid.NewGuid().ToString("N").Substring(0, 8);
            }

            // Use HTTPS URL instead of custom protocol (phones can't handle zwiffo://)
            var qrPayload = $"https://{localIp}:5001/?token={_pairingToken}";
            AddressText.Text = qrPayload;
            QrPayloadText.Text = qrPayload;

            using var qrGenerator = new QRCodeGenerator();
            var qrCodeData = qrGenerator.CreateQrCode(qrPayload, QRCodeGenerator.ECCLevel.Q);
            var qrCode = new PngByteQRCode(qrCodeData);
            var qrCodeBytes = qrCode.GetGraphic(20);

            // Display QR code
            var bitmapImage = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using var writer = new Windows.Storage.Streams.DataWriter(stream);
            writer.WriteBytes(qrCodeBytes);
            await writer.StoreAsync();
            stream.Seek(0);
            await bitmapImage.SetSourceAsync(stream);

            QrCodeImage.Source = bitmapImage;
            AddressText.Text = $"{localIp}:5001";
        }
        catch (Exception ex)
        {
            AddressText.Text = $"QR Error: {ex.Message}\n{ex.StackTrace}";
            QrPayloadText.Text = $"Error: {ex.Message}";
        }
    }

    private string GetLocalIpAddress()
    {
        // Get the first non-loopback IPv4 address
        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up)
                continue;

            var ipProperties = networkInterface.GetIPProperties();
            foreach (var ipAddress in ipProperties.UnicastAddresses)
            {
                if (ipAddress.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(ipAddress.Address))
                {
                    return ipAddress.Address.ToString();
                }
            }
        }

        return "127.0.0.1";
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
        {
            var items = await e.DataView.GetStorageItemsAsync();
            foreach (var item in items)
            {
                if (item is Windows.Storage.StorageFile file)
                {
                    AddSharedFile(file.Path, file.Name);
                }
            }
        }
    }

    private async void OnSelectFiles(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.ViewMode = PickerViewMode.List;
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeFilter.Add("*");

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var files = await picker.PickMultipleFilesAsync();
        foreach (var file in files)
        {
            AddSharedFile(file.Path, file.Name);
        }
    }

    private void AddSharedFile(string path, string name)
    {
        var file = new SharedFile
        {
            FilePath = path,
            FileName = name
        };
        _sharedFiles.Add(file);
        SharedFilesList.ItemsSource = null;
        SharedFilesList.ItemsSource = _sharedFiles;

        // Add to FileTransferService for phone to see
        // We'll need to get the service from the web host
        if (_webHost != null)
        {
            var fileTransferService = _webHost.Services.GetRequiredService<FileTransferService>();
            fileTransferService.AddSharedFile(path, name);
        }
    }

    private void OnRemoveFile(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is SharedFile file)
        {
            _sharedFiles.Remove(file);
            SharedFilesList.ItemsSource = null;
            SharedFilesList.ItemsSource = _sharedFiles;

            // Remove from FileTransferService
            if (_webHost != null)
            {
                var fileTransferService = _webHost.Services.GetRequiredService<FileTransferService>();
                fileTransferService.RemoveSharedFile(file.FilePath);
            }
        }
    }

    private void OnApproveDevice(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is PendingDeviceViewModel device)
        {
            if (_sessionService == null) return;

            try
            {
                var sessionId = _sessionService.ApprovePairing(device.Token, device.DeviceName);

                // Remove from pending and add to connected
                _pendingDevices.Remove(device);
                PendingDevicesList.ItemsSource = null;
                PendingDevicesList.ItemsSource = _pendingDevices;

                // Refresh connected devices
                RefreshDeviceLists(null);
            }
            catch (Exception ex)
            {
                // Show error to user
                var errorDialog = new ContentDialog
                {
                    Title = "Error",
                    Content = $"Failed to approve device: {ex.Message}",
                    CloseButtonText = "OK",
                    XamlRoot = Content.XamlRoot
                };
                _ = errorDialog.ShowAsync();
            }
        }
    }

    private void OnDisconnectDevice(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is ConnectedDeviceViewModel device)
        {
            if (_sessionService == null) return;

            _sessionService.RemoveSession(device.SessionId);

            // Refresh connected devices
            RefreshDeviceLists(null);
        }
    }

    private void OnShowHelp(object sender, RoutedEventArgs e)
    {
        var helpWindow = new CertificateHelpWindow();
        helpWindow.Activate();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _refreshTimer?.Dispose();
        _hubConnection?.DisposeAsync();
        _webHost?.Dispose();
    }
}

public class SharedFile
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
}

public class PendingDeviceViewModel
{
    public string Token { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
}

public class ConnectedDeviceViewModel
{
    public string SessionId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string ConnectedAt { get; set; } = string.Empty;
}


