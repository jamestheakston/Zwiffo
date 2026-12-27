using Microsoft.AspNetCore.SignalR;

namespace Zwiffo.Server.Services;

public class TransferHub : Hub
{
    private readonly SessionService _sessionService;
    private readonly FileTransferService _fileTransferService;

    public TransferHub(SessionService sessionService, FileTransferService fileTransferService)
    {
        _sessionService = sessionService;
        _fileTransferService = fileTransferService;
    }

    public async Task JoinSession(string sessionId)
    {
        if (!_sessionService.ValidateSession(sessionId))
        {
            throw new HubException("Invalid session");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"session_{sessionId}");
    }

    public async Task LeaveSession(string sessionId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"session_{sessionId}");
    }

    public async Task RequestPairing(string token, string deviceName)
    {
        var pairing = _sessionService.GetPendingPairing(token);
        if (pairing == null)
        {
            throw new HubException("Invalid or expired pairing token");
        }

        // Notify desktop app about pairing request
        await Clients.All.SendAsync("PairingRequested", new
        {
            token,
            deviceName,
            requestedAt = DateTime.UtcNow
        });
    }

    public async Task CancelUpload(string sessionId, string uploadId)
    {
        if (!_sessionService.ValidateSession(sessionId))
        {
            throw new HubException("Invalid session");
        }

        _fileTransferService.CancelChunkedUpload(uploadId);

        await Clients.Group($"session_{sessionId}").SendAsync("UploadCancelled", new { uploadId });
    }

    public async Task CancelDownload(string sessionId, string fileName)
    {
        if (!_sessionService.ValidateSession(sessionId))
        {
            throw new HubException("Invalid session");
        }

        await Clients.Group($"session_{sessionId}").SendAsync("DownloadCancelled", new { fileName });
    }
}
