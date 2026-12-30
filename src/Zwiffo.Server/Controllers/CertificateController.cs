using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Mvc;
using Zwiffo.Server.Services;

namespace Zwiffo.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CertificateController : Controller
{
    private readonly CertificateService _certificateService;

    public CertificateController(CertificateService certificateService)
    {
        _certificateService = certificateService;
    }

    [HttpGet("download")]
    public ActionResult DownloadCertificate()
    {
        var cert = _certificateService.GetOrCreateCertificate();

        // Export as DER format for easier installation on phones
        var certBytes = cert.Export(X509ContentType.Cert);

        return File(certBytes, "application/x-x509-ca-cert", "zwiffo-certificate.cer");
    }

    [HttpGet("thumbprint")]
    public ActionResult GetThumbprint()
    {
        var thumbprint = _certificateService.GetCertificateThumbprint();
        return Ok(new { thumbprint });
    }
}
