using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Zwiffo.Server.Services;

namespace Zwiffo.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UploadController : Controller
{
    private readonly FileTransferService _fileTransferService;
    private readonly SessionService _sessionService;
    private readonly IHubContext<TransferHub> _hubContext;

    public UploadController(
        FileTransferService fileTransferService,
        SessionService sessionService,
        IHubContext<TransferHub> hubContext)
    {
        _fileTransferService = fileTransferService;
        _sessionService = sessionService;
        _hubContext = hubContext;
    }

    [HttpPost("start")]
    [RequestFormLimits(MultipartBodyLengthLimit = 107374182400)] // 100GB max
    [RequestSizeLimit(107374182400)]
    public async Task<ActionResult> StartUpload(
        [FromHeader] string session,
        IFormFileCollection files,
        CancellationToken cancellationToken)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        if (files == null || files.Count == 0)
        {
            return BadRequest(new { error = "No file provided" });
        }

        var results = new List<object>();

        foreach (var file in files)
        {
            var progress = new Progress<TransferProgress>(progress =>
            {
                _hubContext.Clients.Group($"session_{session}").SendAsync("uploadProgress", progress, cancellationToken);
            });

            try
            {
                var filePath = await _fileTransferService.HandleChunkedUpload(
                    file.OpenReadStream(),
                    file.FileName,
                    file.Length,
                    session,
                    progress,
                    cancellationToken
                );

                results.Add(new { fileName = file.FileName, filePath, success = true });
            }
            catch (OperationCanceledException)
            {
                results.Add(new { fileName = file.FileName, error = "Upload cancelled" });
            }
            catch (Exception ex)
            {
                results.Add(new { fileName = file.FileName, error = ex.Message });
            }
        }

        return Ok(results);
    }

    [HttpPost("chunk")]
    [RequestFormLimits(MultipartBodyLengthLimit = 107374182400)]
    [RequestSizeLimit(107374182400)]
    public async Task<ActionResult> UploadChunk(
        [FromHeader] string session,
        IFormFile file,
        [FromForm] string chunkIndex,
        [FromForm] string totalChunks,
        [FromForm] string uploadId,
        [FromForm] string fileSize,
        CancellationToken cancellationToken)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        try
        {
            var chunkIndexInt = int.Parse(chunkIndex);
            var totalChunksInt = int.Parse(totalChunks);
            var fileSizeLong = long.Parse(fileSize);

            // Initialize upload if first chunk
            if (chunkIndexInt == 0)
            {
                _fileTransferService.InitializeChunkedUpload(uploadId, file.FileName, fileSizeLong, totalChunksInt);
            }

            // Read chunk data
            using var memoryStream = new MemoryStream();
            await file.CopyToAsync(memoryStream, cancellationToken);
            var chunkData = memoryStream.ToArray();

            // Process chunk with progress reporting
            var progress = new Progress<TransferProgress>(progressData =>
            {
                _hubContext.Clients.Group($"session_{session}").SendAsync("uploadProgress", progressData, cancellationToken);
            });

            await _fileTransferService.ProcessChunk(uploadId, chunkIndexInt, chunkData, progress);

            return Ok(new { received = true, chunkIndex = chunkIndexInt });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("finalize")]
    public async Task<ActionResult> FinalizeUpload(
        [FromHeader] string session,
        [FromBody] FinalizeUploadRequest request)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        try
        {
            var filePath = await _fileTransferService.FinalizeChunkedUpload(request.UploadId);
            return Ok(new { filePath, success = true });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("cancel")]
    public ActionResult CancelUpload(
        [FromHeader] string session,
        [FromBody] CancelRequest request)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        _fileTransferService.CancelTransfer(request.TransferId);
        return Ok(new { cancelled = true });
    }
}

public class CancelRequest
{
    public string TransferId { get; set; } = string.Empty;
}

public class FinalizeUploadRequest
{
    public string UploadId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int TotalChunks { get; set; }
}
