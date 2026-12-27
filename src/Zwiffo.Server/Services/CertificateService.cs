using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Zwiffo.Server.Services;

public class CertificateService
{
    private const string CertificateSubject = "CN=Zwiffo Local Transfer";
    private const string CertificatePassword = "zwiffo-local-cert-2024";
    private static readonly string CertPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zwiffo",
        "certificate.pfx"
    );

    public X509Certificate2 GetOrCreateCertificate()
    {
        var certDir = Path.GetDirectoryName(CertPath);
        if (!Directory.Exists(certDir))
        {
            Directory.CreateDirectory(certDir);
        }

        if (File.Exists(CertPath))
        {
            try
            {
                return new X509Certificate2(CertPath, CertificatePassword);
            }
            catch
            {
                File.Delete(CertPath);
            }
        }

        return CreateSelfSignedCertificate();
    }

    private X509Certificate2 CreateSelfSignedCertificate()
    {
        using var rsa = RSA.Create(2048);

        var request = new CertificateRequest(
            CertificateSubject,
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );

        // Add extensions for HTTPS
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
                critical: true
            )
        );

        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension(
                new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, // Server Authentication
                critical: true
            )
        );

        // Add Subject Alternative Name for localhost and local IPs
        var sanBuilder = new SubjectAlternativeNameBuilder();
        sanBuilder.AddDnsName("localhost");
        sanBuilder.AddIpAddress(System.Net.IPAddress.Loopback);
        sanBuilder.AddIpAddress(System.Net.IPAddress.IPv6Loopback);
        request.CertificateExtensions.Add(sanBuilder.Build());

        var certificate = request.CreateSelfSigned(
            DateTimeOffset.Now.AddDays(-1),
            DateTimeOffset.Now.AddYears(10)
        );

        // Export with password to protect private key
        var pfxBytes = certificate.Export(X509ContentType.Pfx, CertificatePassword);
        File.WriteAllBytes(CertPath, pfxBytes);

        // Set file permissions to restrict access (owner only)
        if (OperatingSystem.IsWindows())
        {
            var fileInfo = new FileInfo(CertPath);
            fileInfo.Attributes |= FileAttributes.Encrypted;
        }

        return new X509Certificate2(CertPath, CertificatePassword);
    }

    public string GetCertificateThumbprint()
    {
        var cert = GetOrCreateCertificate();
        return cert.Thumbprint ?? string.Empty;
    }
}
