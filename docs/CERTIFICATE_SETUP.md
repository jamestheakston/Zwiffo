# Certificate Setup for Zwiffo

Zwiffo generates a unique self-signed HTTPS certificate on each PC for secure local network transfers. Since this certificate is self-signed, you'll need to trust it on your phone to connect.

## How the Certificate Works

- Zwiffo automatically generates a unique certificate on first launch
- The certificate is stored in `%LocalAppData%\Zwiffo\certificate.pfx`
- The private key is password-protected and only accessible to the current user
- The certificate is valid for 10 years
- The certificate includes Subject Alternative Names for localhost and local IP addresses

## Trusting the Certificate on iPhone

1. **Scan the QR code** in the Zwiffo app
2. **Safari will show a warning** "Cannot verify server identity" or similar
3. **Tap "Details"** or the warning icon
4. **Tap the certificate** to view it
5. **Tap "Install Certificate"** or similar option
6. **Enter your iPhone passcode** when prompted
7. **Choose "Install"** and confirm
8. **Go to Settings > General > About > Certificate Trust Settings**
9. **Find the Zwiffo certificate** and enable "Full Trust"

Now Safari (and the Zwiffo web app) will trust the certificate.

## Trusting the Certificate on Android

1. **Scan the QR code** in the Zwiffo app
2. **Chrome will show a warning** "Your connection is not private"
3. **Tap "Advanced"** or the warning icon
4. **Tap "Proceed to [IP address]"** (unsafe) - this is a temporary workaround
5. **For permanent trust:**
   - Download the certificate by navigating to `https://[IP]:5001/certificate` in Chrome
   - Go to **Settings > Security > Encryption & credentials > Install from storage**
   - Select the downloaded certificate file
   - Enter a name (e.g., "Zwiffo") and choose "VPN and apps" or "Wi-Fi"
   - Confirm the installation

## Alternative: Install Certificate via PC

You can also extract and manually install the certificate:

1. **On Windows**, open PowerShell as administrator
2. **Run:**
   ```powershell
   certutil -f -p zwiffo-local-cert-2024 -exportPFX "%LocalAppData%\Zwiffo\certificate.pfx" "%USERPROFILE%\Desktop\zwiffo-cert.cer"
   ```
3. **Transfer the .cer file** to your phone via email, cloud, or USB
4. **Install it** using the steps above for your platform

## Security Notes

- The certificate is only used for local network communication
- It's not signed by a public Certificate Authority (which is normal for self-signed certs)
- The private key never leaves your PC
- Each PC has a unique certificate
- Certificates are only valid for the local network (no internet exposure)

## Troubleshooting

**Certificate still not trusted after installation:**
- iPhone: Make sure you enabled "Full Trust" in Certificate Trust Settings
- Android: Try restarting your phone after installing
- Both: Clear browser cache and try again

**Can't install certificate:**
- iPhone: Ensure you have a passcode set (required for certificate installation)
- Android: Some Android versions restrict self-signed certificate installation

**Certificate expired:**
- Delete `%LocalAppData%\Zwiffo\certificate.pfx` and restart Zwiffo to generate a new one
- Reinstall the new certificate on your phone
