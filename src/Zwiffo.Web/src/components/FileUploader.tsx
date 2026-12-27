import { useState, useRef } from 'react'
import * as signalR from '@microsoft/signalr'
import './FileUploader.css'

interface FileUploaderProps {
  sessionId: string
  serverAddress: string
}

interface UploadProgress {
  fileName: string
  progress: number
  speed: string
  status: 'uploading' | 'complete' | 'error'
  error?: string
}

const CHUNK_SIZE = 1024 * 1024 // 1MB chunks
const PARALLEL_CHUNKS = 3 // Upload 3 chunks in parallel

function FileUploader({ sessionId, serverAddress }: FileUploaderProps) {
  const [files, setFiles] = useState<FileList | null>(null)
  const [uploads, setUploads] = useState<UploadProgress[]>([])
  const fileInputRef = useRef<HTMLInputElement>(null)
  const hubConnectionRef = useRef<signalR.HubConnection | null>(null)

  const handleFileSelect = (e: React.ChangeEvent<HTMLInputElement>) => {
    if (e.target.files) {
      setFiles(e.target.files)
    }
  }

  const handleUpload = async () => {
    if (!files || files.length === 0) return

    // Connect to SignalR for progress updates
    if (!hubConnectionRef.current) {
      const connection = new signalR.HubConnectionBuilder()
        .withUrl(`https://${serverAddress}/hub`)
        .build()

      connection.on('uploadProgress', (progress: any) => {
        setUploads(prev => prev.map(u =>
          u.fileName === progress.fileName || u.fileName === progress.transferId
            ? {
                ...u,
                progress: progress.bytesTransferred / progress.totalBytes * 100,
                speed: formatSpeed(progress.speed),
                status: progress.isComplete ? 'complete' : 'uploading'
              }
            : u
        ))
      })

      connection.on('uploadCancelled', (cancelled: any) => {
        setUploads(prev => prev.map(u =>
          u.fileName === cancelled.uploadId || u.fileName === cancelled.fileName
            ? { ...u, status: 'error', error: 'Cancelled by user' }
            : u
        ))
      })

      await connection.start()
      hubConnectionRef.current = connection
    }

    const uploadPromises = Array.from(files).map(async (file) => {
      const uploadId = `${file.name}-${Date.now()}`
      setUploads(prev => [...prev, {
        fileName: file.name,
        progress: 0,
        speed: '0 MB/s',
        status: 'uploading'
      }])

      try {
        await uploadFileInChunks(file, uploadId)
      } catch (err) {
        setUploads(prev => prev.map(u =>
          u.fileName === file.name
            ? { ...u, status: 'error', error: err instanceof Error ? err.message : 'Unknown error' }
            : u
        ))
      }
    })

    await Promise.all(uploadPromises)
    setFiles(null)
    if (fileInputRef.current) {
      fileInputRef.current.value = ''
    }
  }

  const uploadFileInChunks = async (file: File, uploadId: string) => {
    const totalChunks = Math.ceil(file.size / CHUNK_SIZE)
    const chunks: Array<{ index: number; start: number; end: number; data: ArrayBuffer }> = []

    // Create chunks
    for (let i = 0; i < totalChunks; i++) {
      const start = i * CHUNK_SIZE
      const end = Math.min(start + CHUNK_SIZE, file.size)
      const chunk = file.slice(start, end)
      const data = await chunk.arrayBuffer()
      chunks.push({ index: i, start, end, data })
    }

    // Upload chunks in parallel with retry logic
    const uploadChunk = async (chunk: { index: number; start: number; end: number; data: ArrayBuffer }, retryCount = 0): Promise<void> => {
      const formData = new FormData()
      formData.append('file', new Blob([chunk.data]), file.name)
      formData.append('chunkIndex', chunk.index.toString())
      formData.append('totalChunks', totalChunks.toString())
      formData.append('uploadId', uploadId)
      formData.append('fileSize', file.size.toString())

      try {
        const response = await fetch(`https://${serverAddress}/api/upload/chunk`, {
          method: 'POST',
          headers: {
            'session': sessionId
          },
          body: formData
        })

        if (!response.ok) {
          throw new Error(`Chunk ${chunk.index} upload failed`)
        }

        await response.json()
      } catch (err) {
        if (retryCount < 3) {
          // Retry with exponential backoff
          await new Promise(resolve => setTimeout(resolve, Math.pow(2, retryCount) * 1000))
          return uploadChunk(chunk, retryCount + 1)
        }
        throw err
      }
    }

    // Process chunks with parallelism
    for (let i = 0; i < chunks.length; i += PARALLEL_CHUNKS) {
      const batch = chunks.slice(i, i + PARALLEL_CHUNKS)
      await Promise.all(batch.map(chunk => uploadChunk(chunk)))

      // Update progress
      const uploadedChunks = i + batch.length
      const progress = (uploadedChunks / totalChunks) * 100
      setUploads(prev => prev.map(u =>
        u.fileName === file.name
          ? { ...u, progress }
          : u
      ))
    }

    // Finalize upload
    const finalizeResponse = await fetch(`https://${serverAddress}/api/upload/finalize`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'session': sessionId
      },
      body: JSON.stringify({
        uploadId,
        fileName: file.name,
        fileSize: file.size,
        totalChunks
      })
    })

    if (!finalizeResponse.ok) {
      throw new Error('Failed to finalize upload')
    }
  }

  const handleCancel = (upload: UploadProgress) => {
    if (hubConnectionRef.current) {
      hubConnectionRef.current.invoke('CancelUpload', sessionId, upload.fileName)
    }
    setUploads(prev => prev.filter(u => u.fileName !== upload.fileName))
  }

  const handleClear = () => {
    setUploads([])
  }

  const formatSpeed = (bytesPerSecond: number) => {
    if (bytesPerSecond < 1024) return `${bytesPerSecond.toFixed(1)} B/s`
    if (bytesPerSecond < 1024 * 1024) return `${(bytesPerSecond / 1024).toFixed(1)} KB/s`
    return `${(bytesPerSecond / (1024 * 1024)).toFixed(1)} MB/s`
  }

  return (
    <div className="file-uploader">
      <input
        ref={fileInputRef}
        type="file"
        multiple
        onChange={handleFileSelect}
        className="file-input"
      />
      <div className="upload-actions">
        <button
          className="btn btn-primary"
          onClick={handleUpload}
          disabled={!files || files.length === 0}
        >
          Upload Files
        </button>
        {uploads.length > 0 && (
          <button className="btn btn-secondary" onClick={handleClear}>
            Clear
          </button>
        )}
      </div>

      {uploads.length > 0 && (
        <div className="upload-list">
          {uploads.map((upload, index) => (
            <div key={index} className="upload-item">
              <div className="upload-info">
                <span className="upload-name">{upload.fileName}</span>
                <span className={`upload-status ${upload.status}`}>
                  {upload.status === 'uploading' && `${upload.progress.toFixed(1)}%`}
                  {upload.status === 'complete' && '✓ Complete'}
                  {upload.status === 'error' && '✗ Error'}
                </span>
              </div>
              {upload.status === 'uploading' && (
                <div className="upload-actions-inline">
                  <button className="btn btn-danger btn-small" onClick={() => handleCancel(upload)}>
                    Cancel
                  </button>
                </div>
              )}
              {upload.status === 'uploading' && (
                <div className="progress-bar">
                  <div
                    className="progress-fill"
                    style={{ width: `${upload.progress}%` }}
                  />
                </div>
              )}
              {upload.status === 'uploading' && upload.speed !== '0 MB/s' && (
                <p className="speed-text">{upload.speed}</p>
              )}
              {upload.status === 'error' && (
                <p className="error-text">{upload.error}</p>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  )
}

export default FileUploader
