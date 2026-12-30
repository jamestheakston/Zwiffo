using System.Buffers;
using System.Collections.Concurrent;
using System.IO.Pipelines;

namespace Zwiffo.Server.Services;

public class FileTransferService
{
    private readonly string _uploadDirectory;
    private readonly ConcurrentDictionary<string, ActiveTransfer> _activeTransfers = new();
    private readonly ConcurrentDictionary<string, ChunkedUpload> _chunkedUploads = new();
    private readonly ConcurrentDictionary<string, SharedFileInfo> _sharedFiles = new();
    private const int BufferSize = 64 * 1024; // 64KB chunks

    public FileTransferService()
    {
        _uploadDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "Zwiffo"
        );

        if (!Directory.Exists(_uploadDirectory))
        {
            Directory.CreateDirectory(_uploadDirectory);
        }
    }

    public string GetUploadDirectory()
    {
        return _uploadDirectory;
    }

    public string SanitizeFileName(string fileName)
    {
        // Remove path traversal attempts
        var sanitized = fileName
            .Replace("..", "")
            .Replace("/", "")
            .Replace("\\", "")
            .Replace("\0", "");

        // Keep only safe characters
        var safeChars = sanitized.Where(c =>
            char.IsLetterOrDigit(c) ||
            c == ' ' ||
            c == '-' ||
            c == '_' ||
            c == '.' ||
            c == '(' ||
            c == ')'
        );

        var result = new string(safeChars.ToArray());

        // Ensure we have a filename
        if (string.IsNullOrWhiteSpace(result))
        {
            result = "unnamed_file";
        }

        return result;
    }

    public string GetUniqueFilePath(string fileName)
    {
        var sanitized = SanitizeFileName(fileName);
        var filePath = Path.Combine(_uploadDirectory, sanitized);

        // If file exists, append a number
        var counter = 1;
        while (File.Exists(filePath))
        {
            var nameWithoutExt = Path.GetFileNameWithoutExtension(sanitized);
            var extension = Path.GetExtension(sanitized);
            filePath = Path.Combine(_uploadDirectory, $"{nameWithoutExt}_{counter}{extension}");
            counter++;
        }

        return filePath;
    }

    public async Task<string> HandleChunkedUpload(
        Stream inputStream,
        string fileName,
        long fileSize,
        string? sessionId,
        IProgress<TransferProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var filePath = GetUniqueFilePath(fileName);
        var transferId = Guid.NewGuid().ToString("N");

        _activeTransfers[transferId] = new ActiveTransfer
        {
            TransferId = transferId,
            FileName = fileName,
            FilePath = filePath,
            BytesTransferred = 0,
            TotalBytes = fileSize,
            StartTime = DateTime.UtcNow
        };

        try
        {
            await using var fileStream = new FileStream(
                filePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.WriteThrough
            );

            var pipe = new Pipe();
            var reader = pipe.Reader;
            var writer = pipe.Writer;

            // Copy from input stream to pipe in background
            var copyTask = inputStream.CopyToAsync(writer.AsStream(), cancellationToken);

            long totalRead = 0;
            var lastProgressUpdate = DateTime.UtcNow;

            while (true)
            {
                var result = await reader.ReadAsync(cancellationToken);
                var buffer = result.Buffer;

                if (result.IsCompleted && buffer.IsEmpty)
                {
                    break;
                }

                foreach (var segment in buffer)
                {
                    await fileStream.WriteAsync(segment, cancellationToken);
                    totalRead += segment.Length;

                    // Update progress every 100ms
                    if (progress != null && (DateTime.UtcNow - lastProgressUpdate).TotalMilliseconds > 100)
                    {
                        progress.Report(new TransferProgress
                        {
                            TransferId = transferId,
                            BytesTransferred = totalRead,
                            TotalBytes = fileSize,
                            Speed = CalculateSpeed(totalRead, _activeTransfers[transferId].StartTime)
                        });
                        lastProgressUpdate = DateTime.UtcNow;
                    }
                }

                reader.AdvanceTo(buffer.End, buffer.End);
            }

            await fileStream.FlushAsync(cancellationToken);

            // Final progress update
            progress?.Report(new TransferProgress
            {
                TransferId = transferId,
                BytesTransferred = totalRead,
                TotalBytes = fileSize,
                Speed = CalculateSpeed(totalRead, _activeTransfers[transferId].StartTime),
                IsComplete = true
            });

            return filePath;
        }
        finally
        {
            _activeTransfers.TryRemove(transferId, out _);
        }
    }

    public async Task HandleRangeRequest(
        string filePath,
        Stream outputStream,
        long rangeStart,
        long rangeEnd,
        CancellationToken cancellationToken = default)
    {
        await using var fileStream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan
        );

        fileStream.Seek(rangeStart, SeekOrigin.Begin);
        var remaining = rangeEnd - rangeStart + 1;

        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            while (remaining > 0)
            {
                var toRead = (int)Math.Min(BufferSize, remaining);
                var read = await fileStream.ReadAsync(buffer, 0, toRead, cancellationToken);

                if (read == 0)
                {
                    break;
                }

                await outputStream.WriteAsync(buffer, 0, read, cancellationToken);
                remaining -= read;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public bool FileExists(string filePath)
    {
        return File.Exists(filePath) && IsSafePath(filePath);
    }

    public long GetFileSize(string filePath)
    {
        if (!FileExists(filePath))
        {
            return 0;
        }
        return new FileInfo(filePath).Length;
    }

    private bool IsSafePath(string filePath)
    {
        try
        {
            var fullPath = Path.GetFullPath(filePath);
            var uploadFullPath = Path.GetFullPath(_uploadDirectory);
            return fullPath.StartsWith(uploadFullPath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private double CalculateSpeed(long bytesTransferred, DateTime startTime)
    {
        var elapsed = (DateTime.UtcNow - startTime).TotalSeconds;
        if (elapsed <= 0)
        {
            return 0;
        }
        return bytesTransferred / elapsed;
    }

    public ActiveTransfer? GetTransfer(string transferId)
    {
        return _activeTransfers.TryGetValue(transferId, out var transfer) ? transfer : null;
    }

    public void CancelTransfer(string transferId)
    {
        if (_activeTransfers.TryRemove(transferId, out var transfer))
        {
            try
            {
                if (File.Exists(transfer.FilePath))
                {
                    File.Delete(transfer.FilePath);
                }
            }
            catch
            {
                // Ignore deletion errors
            }
        }
    }

    public string InitializeChunkedUpload(string uploadId, string fileName, long fileSize, int totalChunks)
    {
        var sanitized = SanitizeFileName(fileName);
        var tempPath = Path.Combine(_uploadDirectory, $".tmp_{uploadId}_{sanitized}");

        _chunkedUploads[uploadId] = new ChunkedUpload
        {
            UploadId = uploadId,
            FileName = fileName,
            FilePath = tempPath,
            FileSize = fileSize,
            TotalChunks = totalChunks,
            ReceivedChunks = new ConcurrentDictionary<int, bool>(),
            StartTime = DateTime.UtcNow
        };

        return tempPath;
    }

    public async Task ProcessChunk(string uploadId, int chunkIndex, byte[] chunkData, IProgress<TransferProgress>? progress = null)
    {
        if (!_chunkedUploads.TryGetValue(uploadId, out var upload))
        {
            throw new InvalidOperationException("Upload not found");
        }

        // Write chunk to temp file
        using var fileStream = new FileStream(
            upload.FilePath,
            FileMode.Append,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.WriteThrough
        );

        await fileStream.WriteAsync(chunkData, 0, chunkData.Length);
        upload.ReceivedChunks[chunkIndex] = true;

        // Report progress
        progress?.Report(new TransferProgress
        {
            TransferId = uploadId,
            BytesTransferred = upload.ReceivedChunks.Count * (upload.FileSize / upload.TotalChunks),
            TotalBytes = upload.FileSize,
            Speed = CalculateSpeed(upload.ReceivedChunks.Count * (upload.FileSize / upload.TotalChunks), upload.StartTime)
        });
    }

    public async Task<string> FinalizeChunkedUpload(string uploadId)
    {
        if (!_chunkedUploads.TryRemove(uploadId, out var upload))
        {
            throw new InvalidOperationException("Upload not found");
        }

        // Verify all chunks received
        if (upload.ReceivedChunks.Count != upload.TotalChunks)
        {
            // Clean up
            try { File.Delete(upload.FilePath); } catch { }
            throw new InvalidOperationException($"Missing chunks: received {upload.ReceivedChunks.Count} of {upload.TotalChunks}");
        }

        // Move to final location
        var finalPath = GetUniqueFilePath(upload.FileName);
        File.Move(upload.FilePath, finalPath);

        return finalPath;
    }

    public void CancelChunkedUpload(string uploadId)
    {
        if (_chunkedUploads.TryRemove(uploadId, out var upload))
        {
            try
            {
                if (File.Exists(upload.FilePath))
                {
                    File.Delete(upload.FilePath);
                }
            }
            catch
            {
                // Ignore deletion errors
            }
        }
    }

    public void AddSharedFile(string filePath, string fileName)
    {
        if (!File.Exists(filePath) || !IsSafePath(filePath))
        {
            throw new ArgumentException("Invalid file path");
        }

        var fileInfo = new FileInfo(filePath);
        _sharedFiles[filePath] = new SharedFileInfo
        {
            FilePath = filePath,
            FileName = fileName,
            FileSize = fileInfo.Length,
            AddedAt = DateTime.UtcNow
        };
    }

    public void RemoveSharedFile(string filePath)
    {
        _sharedFiles.TryRemove(filePath, out _);
    }

    public IEnumerable<SharedFileInfo> GetSharedFiles()
    {
        return _sharedFiles.Values;
    }

    public SharedFileInfo? GetSharedFile(string filePath)
    {
        return _sharedFiles.TryGetValue(filePath, out var file) ? file : null;
    }
}

public class ActiveTransfer
{
    public string TransferId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long BytesTransferred { get; set; }
    public long TotalBytes { get; set; }
    public DateTime StartTime { get; set; }
}

public class TransferProgress
{
    public string TransferId { get; set; } = string.Empty;
    public long BytesTransferred { get; set; }
    public long TotalBytes { get; set; }
    public double Speed { get; set; } // bytes per second
    public bool IsComplete { get; set; }
}

public class ChunkedUpload
{
    public string UploadId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int TotalChunks { get; set; }
    public ConcurrentDictionary<int, bool> ReceivedChunks { get; set; } = new();
    public DateTime StartTime { get; set; }
}

public class SharedFileInfo
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime AddedAt { get; set; }
}
