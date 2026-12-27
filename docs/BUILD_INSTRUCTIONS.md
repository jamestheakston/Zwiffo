# Build Instructions for Zwiffo

## Prerequisites

### Windows PC (for building)
- Windows 10 version 1809 or later (Windows 11 recommended)
- Visual Studio 2022 (or Visual Studio Build Tools)
  - Workload: ".NET desktop development"
  - Workload: "Universal Windows Platform development"
- .NET 8.0 SDK
- Windows SDK (included with Visual Studio)
- Node.js 18+ (for building the React web app)

### For Phone Testing
- iOS device (iPhone/iPad) with Safari
- Android device with Chrome
- Both devices on the same local network as the PC

## Building the Solution

### Using Visual Studio
1. Open `Zwiffo.sln` in Visual Studio 2022
2. Set configuration to `Release` and platform to `x64`
3. Build the solution (Ctrl+Shift+B)
4. The output will be in `src\Zwiffo.Desktop\bin\x64\Release\net8.0-windows10.0.19041.0\`

### Using Command Line
```powershell
# Navigate to solution directory
cd Zwiffo

# Restore NuGet packages
dotnet restore

# Build the solution
dotnet build --configuration Release --arch x64
```

## Building the Web App

The React web app is built during the Windows app build process, but you can also build it separately:

```powershell
cd src\Zwiffo.Web

# Install dependencies
npm install

# Development server (for testing)
npm run dev

# Production build
npm run build
```

## Packaging as MSIX

### Using Visual Studio
1. Right-click the `Zwiffo.Desktop` project
2. Select "Publish" → "Create App Packages"
3. Choose "Sideloading" (for testing) or "Microsoft Store" (for distribution)
4. Follow the wizard to create the package

### Using Command Line
```powershell
cd src\Zwiffo.Desktop

# Create MSIX package (Release)
dotnet publish --configuration Release --arch x64 --self-contained

# The MSIX will be in:
# bin\x64\Release\net8.0-windows10.0.19041.0\win-x64\publish\
```

### Auto-generated Placeholder Logos
The project now includes production-ready logos generated from the SVG icon:
- `StoreLogo.png` (50x50)
- `Square150x150Logo.png` (150x150)
- `Square44x44Logo.png` (44x44)
- `Wide310x150Logo.png` (310x150)
- `SplashScreen.png` (620x300)

**To regenerate icons:**
```powershell
cd src\Zwiffo.Desktop\Assets
npm install sharp
node generate-icons.js
```

### Creating Custom Logos
To use your own logo:
1. Create an SVG icon with a 256x256 viewBox
2. Save it as `src\Zwiffo.Desktop\Assets\icon.svg`
3. Run the icon generation script above
4. The script will generate all required PNG sizes

**Current icon design:**
- Purple gradient background (#9333EA to #5B21B6)
- White flick/transfer arc symbol
- Rounded squircle shape (modern Windows app style)

## Installing the MSIX

### Sideloading (for testing)
1. Enable sideloading on Windows:
   - Go to Settings > Update & Security > For developers
   - Enable "Sideloading" or "Developer mode"
2. Double-click the `.msix` file to install
3. Or use PowerShell:
   ```powershell
   Add-AppxPackage .\Zwiffo.Desktop_1.0.0.0_x64.msix
   ```

### Windows Store Distribution
1. Create a developer account at https://partner.microsoft.com
2. Reserve the app name "Zwiffo"
3. Upload the MSIX package
4. Submit for certification

## Testing the Build

### After Installation
1. Launch Zwiffo from the Start menu
2. The app will generate a self-signed certificate
3. A QR code will appear with the local IP address
4. Ensure Windows Firewall allows connections on port 5001 (should be automatic via Package.appxmanifest)

### Testing on Phone
1. Connect your phone to the same Wi-Fi network as the PC
2. Open your phone's browser and navigate to `https://[PC-IP]:5001`
3. Trust the security certificate (see `CERTIFICATE_SETUP.md`)
4. The Zwiffo web app should load automatically
5. Or scan the QR code with your phone's camera

### Testing File Transfer
1. Drag files into the Zwiffo desktop app
2. On your phone, refresh the file list
3. Download files from PC to phone
4. Upload files from phone to PC
5. Verify progress updates work correctly

## Troubleshooting Build Issues

**"Windows SDK not found" error:**
- Install Windows SDK from Visual Studio Installer
- Ensure version 10.0.19041.0 or later is installed

**"The package manifest is invalid" error:**
- Check Package.appxmanifest for syntax errors
- Ensure all referenced assets exist in the Assets folder

**MSIX won't install:**
- Ensure sideloading is enabled in Windows settings
- Check that the package is signed (use a test certificate for development)

**Certificate generation fails:**
- Ensure the app has write permissions to %LocalAppData%
- Check Windows Event Viewer for detailed error messages

**Web app not serving:**
- Check that `wwwroot` folder exists in the build output
- Verify the React app was built (`npm run build`)
- Check server logs for static file serving errors

**Firewall blocking connections:**
- Check Windows Firewall settings
- Ensure the desktop2 firewallRules extension is in Package.appxmanifest
- Manually add inbound rule for TCP 5001 if needed

## Development Workflow

### Making Changes
1. Edit the C# code in Visual Studio
2. For web app changes, edit React/TypeScript files in `src\Zwiffo.Web\src`
3. Build the solution (Ctrl+Shift+B)
4. Run the app (F5)

### Hot Reload (Web App)
During development, you can run the web app separately:
```powershell
cd src\Zwiffo.Web
npm run dev
```
Then navigate to `http://localhost:3000` in your browser.
The Vite proxy will forward API requests to the ASP.NET server.

### Debugging
- Set breakpoints in Visual Studio for C# code
- Use browser DevTools for React/TypeScript code
- Use Visual Studio's "Attach to Process" to debug the running app

## Performance Optimization

The app is designed for maximum transfer speed:
- Uses System.IO.Pipelines for streaming
- 64KB buffer size (tunable based on benchmarks)
- Parallel chunk uploads (configurable)
- No compression for file transfers
- HTTP/1.1 vs HTTP/2 benchmarking should be done with real devices

To benchmark and tune:
1. Upload large files (100MB+) from phone to PC
2. Monitor transfer speed in the app
3. Try different buffer sizes in `FileTransferService.cs` (BufferSize constant)
4. Test HTTP/1.1 vs HTTP/2 by modifying Kestrel configuration
5. Adjust parallel upload count in the React app (PARALLEL_CHUNKS constant)
6. Adjust chunk size for downloads (CHUNK_SIZE constant in FileDownloader.tsx)
