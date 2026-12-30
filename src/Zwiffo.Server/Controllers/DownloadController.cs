using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Zwiffo.Server.Services;

namespace Zwiffo.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DownloadController : Controller
{
    private readonly FileTransferService _fileTransferService;
    private readonly SessionService _sessionService;
    private readonly IHubContext<TransferHub> _hubContext;

    public DownloadController(
        FileTransferService fileTransferService,
        SessionService sessionService,
        IHubContext<TransferHub> hubContext)
    {
        _fileTransferService = fileTransferService;
        _sessionService = sessionService;
        _hubContext = hubContext;
    }

    [HttpGet("files")]
    public ActionResult GetAvailableFiles([FromHeader] string session)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        var files = _fileTransferService.GetSharedFiles();
        return Ok(files);
    }

    [HttpGet("download")]
    public async Task<ActionResult> DownloadFile(
        [FromHeader] string session,
        [FromQuery] string filePath,
        CancellationToken cancellationToken)
    {
        if (!_sessionService.ValidateSession(session))
        {
            return Unauthorized();
        }

        if (!_fileTransferService.FileExists(filePath))
        {
            return NotFound();
        }

        var fileLength = _fileTransferService.GetFileSize(filePath);

        // Handle range requests for resumable downloads
        var rangeHeader = Request.Headers.Range.ToString();
        if (!string.IsNullOrEmpty(rangeHeader))
        {
            var rangeResult = ParseRangeHeader(rangeHeader, fileLength);
            if (rangeResult.HasValue)
            {
                Response.StatusCode = 206;
                Response.Headers.Append("Content-Range", $"bytes {rangeResult.Value.Start}-{rangeResult.Value.End}/{fileLength}");
                Response.Headers.Append("Accept-Ranges", "bytes");
                Response.Headers.Append("Content-Length", (rangeResult.Value.End - rangeResult.Value.Start + 1).ToString());

                await _fileTransferService.HandleRangeRequest(
                    filePath,
                    Response.Body,
                    rangeResult.Value.Start,
                    rangeResult.Value.End,
                    cancellationToken
                );

                return new EmptyResult();
            }
        }

        // Full file download
        Response.Headers.Append("Accept-Ranges", "bytes");
        Response.Headers.Append("Content-Length", fileLength.ToString());

        var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            65536,
            FileOptions.Asynchronous | FileOptions.SequentialScan
        );

        return File(stream, "application/octet-stream", Path.GetFileName(filePath));
    }

    private (long Start, long End)? ParseRangeHeader(string rangeHeader, long fileLength)
    {
        // Parse "bytes=start-end" format
        if (!rangeHeader.StartsWith("bytes="))
        {
            return null;
        }

        var rangePart = rangeHeader.Substring(6);
        var parts = rangePart.Split('-');

        if (parts.Length != 2)
        {
            return null;
        }

        if (!long.TryParse(parts[0], out var start))
        {
            return null;
        }

        long end;
        if (string.IsNullOrEmpty(parts[1]))
        {
            end = fileLength - 1;
        }
        else if (!long.TryParse(parts[1], out end))
        {
            return null;
        }

        // Validate range
        if (start < 0 || end >= fileLength || start > end)
        {
            return null;
        }

        return (start, end);
    }
}
