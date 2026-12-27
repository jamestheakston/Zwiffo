using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Zwiffo.Server.Services;

var builder = WebApplication.CreateBuilder(args);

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

// Serve static files from the React build output
var webAppPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
if (!Directory.Exists(webAppPath))
{
    // Fallback to development path
    webAppPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "Zwiffo.Web", "dist");
}

if (Directory.Exists(webAppPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webAppPath),
        RequestPath = ""
    });

    // SPA fallback - serve index.html for all non-API routes
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value ?? "";
        if (!path.StartsWith("/api") && !path.StartsWith("/hub") && !path.StartsWith("/certificate"))
        {
            context.Request.Path = "/index.html";
            await next();
        }
        else
        {
            await next();
        }
    });
}

app.UseRouting();
app.UseAuthorization();

app.MapControllers();
app.MapHub<TransferHub>("/hub");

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
