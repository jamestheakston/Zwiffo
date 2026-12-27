# Zwiffo - Quick Start for James

## What You Need on Your Windows PC

1. **Visual Studio 2022** (Community edition is free)
   - Download from: https://visualstudio.microsoft.com/downloads/
   - During install, select these workloads:
     - ✅ .NET desktop development
     - ✅ Universal Windows Platform development

2. **.NET 8.0 SDK**
   - Usually included with Visual Studio 2022
   - If needed: https://dotnet.microsoft.com/download/dotnet/8.0

3. **Node.js 18+** (for building the web app)
   - Download from: https://nodejs.org/
   - Install the LTS version

## Quick Start Steps

### 1. Open the Project
```powershell
# Navigate to the Zwiffo folder
cd Desktop\Zwiffo

# Open Zwiffo.sln in Visual Studio 2022
# (Double-click the file or right-click → Open with Visual Studio)
```

### 2. Restore Packages
In Visual Studio:
- Right-click the Solution in Solution Explorer
- Click "Restore NuGet Packages"
- Wait for it to complete

### 3. Build the Solution
- Press `Ctrl+Shift+B` or
- Click Build → Build Solution

### 4. Run the App
- Press `F5` or
- Click the green "Play" button at the top

### 5. First Launch
- You'll see a 4-step onboarding wizard
- Click through to learn how it works
- Click "Finish" to complete onboarding

### 6. Test It
- A QR code will appear with your local IP
- On your phone (same Wi-Fi), go to `https://[IP]:5001`
- Trust the certificate (see `docs/CERTIFICATE_SETUP.md` for help)
- Scan the QR code with your phone camera
- Approve the pairing request on your PC
- Try transferring files!

**Note:** The app icons are already generated and included in the project. No additional setup needed!

## Troubleshooting

**"Windows SDK not found" error:**
- Open Visual Studio Installer
- Click "Modify" on Visual Studio 2022
- Go to "Individual Components"
- Search for "Windows 10 SDK" and install version 10.0.19041.0 or later

**Build fails with missing packages:**
- Right-click Solution → Restore NuGet Packages
- Make sure you have an internet connection

**App won't start:**
- Make sure you're running it in Debug or Release mode (x64 platform)
- Check the Output window for error messages

**Phone can't connect:**
- Make sure phone and PC are on the same Wi-Fi
- Check Windows Firewall allows port 5001 (should be automatic)
- Try disabling VPN on both devices temporarily

## Creating an MSIX Installer (Optional)

If you want to create an installable package:

1. Right-click `Zwiffo.Desktop` project
2. Select "Publish" → "Create App Packages"
3. Choose "Sideloading"
4. Follow the wizard
5. The `.msix` file will be created - double-click to install

## Project Structure

```
Zwiffo/
├── src/
│   ├── Zwiffo.Desktop/          # Windows app (C# + WinUI 3)
│   ├── Zwiffo.Server/           # ASP.NET server
│   └── Zwiffo.Web/              # React phone app
├── docs/
│   ├── CERTIFICATE_SETUP.md     # How to trust certificate on phone
│   └── BUILD_INSTRUCTIONS.md    # Detailed build guide
└── FOR_JAMES.md                 # This file
```

## What to Edit

- **Windows UI**: `src/Zwiffo.Desktop/MainWindow.xaml` and `.xaml.cs`
- **Server logic**: `src/Zwiffo.Server/Controllers/` and `Services/`
- **Phone UI**: `src/Zwiffo.Web/src/components/`
- **Styling**: `src/Zwiffo.Web/src/*.css`

## Performance Tuning

If transfers are slow, try adjusting these constants:

- **Buffer size**: `src/Zwiffo.Server/Services/FileTransferService.cs` line 7 (BufferSize = 64 * 1024)
- **Upload chunks**: `src/Zwiffo.Web/src/components/FileUploader.tsx` line 16 (CHUNK_SIZE)
- **Parallel uploads**: `src/Zwiffo.Web/src/components/FileUploader.tsx` line 17 (PARALLEL_CHUNKS)

Good starting points:
- Buffer size: 64KB to 1MB
- Chunk size: 512KB to 2MB
- Parallel chunks: 2 to 4

## Need Help?

- **Certificate trust issues**: See `docs/CERTIFICATE_SETUP.md`
- **Build issues**: See `docs/BUILD_INSTRUCTIONS.md`
- **Code questions**: Check the code comments throughout the project

Enjoy Zwiffo! 🚀
