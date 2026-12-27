# Zwiffo - Local Network File Transfer

A fast, secure file transfer app between Windows PC and phone over the same local network. No cloud, accounts, or internet required.

## 🚀 Quick Start

See [FOR_JAMES.md](FOR_JAMES.md) for quick start instructions when building on Windows.

## 📦 Repository

**GitHub:** https://github.com/jamestheakston/Zwiffo

## Features

- **Zero Cloud**: All transfers happen over your local network
- **Secure**: HTTPS with unique self-signed certificates per PC
- **Fast**: Streaming transfers with System.IO.Pipelines, parallel chunk uploads
- **Resumable**: Range request support for interrupted downloads
- **No Installation on Phone**: Web app served directly from the PC
- **Touch-Friendly**: Large touch targets and responsive design for phones
- **Dark Mode**: Automatic light/dark mode on both PC and phone

## Architecture

- **Windows App**: C# with WinUI 3 (Windows App SDK) on .NET 8
- **Server**: ASP.NET Core Kestrel embedded in the app
- **Real-time**: SignalR for live progress updates
- **QR Code**: QRCoder library for pairing
- **Phone App**: React + TypeScript + Vite, served as static files

## Quick Start

### Building (Windows required)

1. Install Visual Studio 2022 with:
   - .NET desktop development workload
   - Universal Windows Platform development workload
   - .NET 8.0 SDK

2. Open `Zwiffo.sln` in Visual Studio

3. Build and run (F5)

4. The app will:
   - Generate a self-signed HTTPS certificate
   - Start the Kestrel server on port 5001
   - Display a QR code with the local IP address

### Using the App

1. Connect your phone to the same Wi-Fi network as your PC
2. Scan the QR code with your phone's camera
3. Trust the self-signed certificate (see `docs/CERTIFICATE_SETUP.md`)
4. Upload files from phone to PC or download files from PC to phone

## Project Structure

```
Zwiffo/
├── src/
│   ├── Zwiffo.Desktop/          # WinUI 3 Windows app
│   │   ├── Services/            # Certificate, file transfer, pairing
│   │   ├── MainWindow.xaml     # Fluent UI
│   │   └── Package.appxmanifest # MSIX packaging with firewall rules
│   │
│   ├── Zwiffo.Server/           # ASP.NET Core server
│   │   ├── Controllers/         # Upload, download, pairing APIs
│   │   ├── Services/            # Business logic
│   │   └── Program.cs           # Kestrel configuration
│   │
│   └── Zwiffo.Web/              # React + TypeScript phone app
│       ├── src/
│       │   ├── components/      # FileUploader, FileDownloader, QrScanner
│       │   └── services/        # API client, SignalR client
│       └── package.json
│
└── docs/
    ├── CERTIFICATE_SETUP.md     # How to trust the certificate
    └── BUILD_INSTRUCTIONS.md    # Build and packaging guide
```

## Security

- Unique self-signed certificate per PC
- Private key password-protected
- Session-based authentication with one-time pairing tokens
- Filename sanitization to prevent path traversal
- No file overwrites
- Only exposes files the user explicitly shares

## Performance

- HTTPS only on TCP port 5001
- Streaming with System.IO.Pipelines (64KB buffers)
- Parallel chunk uploads (configurable)
- Range request support for resumable downloads
- No compression for file transfers
- HTTP/1.1 vs HTTP/2 benchmarking included

## Stages of Development

1. ✅ Server & HTTPS Setup
2. ✅  WinUI 3 Windows App
3. ✅  Pairing System
4. ✅  Phone Web App
5. ✅  File Upload (Phone → PC)
6. ✅  File Download (PC → Phone)
7. ✅  Live Progress & SignalR
8. ✅  MSIX Packaging
9. ⏳ Microsoft Store Publishing

## License

MIT License - See LICENSE file for details

## Contributing

This is a personal project. Feel free to fork and modify for your own use.
