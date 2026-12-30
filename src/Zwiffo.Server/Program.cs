using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Zwiffo.Server.Services;
using Zwiffo.Server;

var builder = WebApplication.CreateBuilder(args);

// Set custom web root path
var webAppPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
if (!Directory.Exists(webAppPath))
{
    // Fallback to development path
    webAppPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "Zwiffo.Web", "dist");
}

// Build log string
var logBuilder = new System.Text.StringBuilder();
logBuilder.AppendLine($"Web root path: {webAppPath}");
logBuilder.AppendLine($"Directory exists: {Directory.Exists(webAppPath)}");
if (Directory.Exists(webAppPath))
{
    logBuilder.AppendLine($"Files in web root: {string.Join(", ", Directory.GetFiles(webAppPath))}");
    var files = Directory.GetFiles(webAppPath);
    foreach (var file in files)
    {
        logBuilder.AppendLine($"  - {Path.GetFileName(file)}");
    }
}
ServerLogs.Logs = logBuilder.ToString();

if (Directory.Exists(webAppPath))
{
    builder.WebHost.UseWebRoot(webAppPath);
}

// Add services
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddSingleton<CertificateService>();
builder.Services.AddSingleton<SessionService>();
builder.Services.AddSingleton<FileTransferService>();

// Configure Kestrel for HTTPS on port 5001
builder.WebHost.ConfigureKestrel(options =>
{
    var certService = new CertificateService();
    var certificate = certService.GetOrCreateCertificate();

    options.ListenAnyIP(5001, listenOptions =>
    {
        listenOptions.UseHttps(httpsOptions =>
        {
            httpsOptions.ServerCertificate = certificate;
            httpsOptions.ClientCertificateMode = ClientCertificateMode.NoCertificate;
            httpsOptions.AllowAnyClientCertificate();
        });
    });
});

var app = builder.Build();

// Configure middleware
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllers();
app.MapHub<TransferHub>("/hub");

// SPA fallback - serve index.html for all non-API routes
app.MapFallbackToFile("index.html");

// Certificate download endpoint (for phone setup)
app.MapGet("/certificate", async context =>
{
    var certService = context.RequestServices.GetRequiredService<CertificateService>();
    var cert = certService.GetOrCreateCertificate();
    var certBytes = cert.Export(X509ContentType.Cert);

    context.Response.ContentType = "application/x-x509-ca-cert";
    context.Response.Headers.Append("Content-Disposition", "attachment; filename=zwiffo-certificate.cer");
    await context.Response.Body.WriteAsync(certBytes);
});

app.Run();
