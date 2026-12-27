import { useState, useEffect, useRef } from 'react'
import * as signalR from '@microsoft/signalr'
import './FileDownloader.css'

interface FileDownloaderProps {
  sessionId: string
  serverAddress: string
}

interface SharedFile {
  name: string
  size: number
  path: string
  addedAt: string
}

interface DownloadProgress {
  fileName: string
  progress: number
  speed: string
  status: 'downloading' | 'complete' | 'error'
  error?: string
}

const CHUNK_SIZE = 1024 * 1024 // 1MB chunks for download

function FileDownloader({ sessionId, serverAddress }: FileDownloaderProps) {
  const [files, setFiles] = useState<SharedFile[]>([])
  const [downloads, setDownloads] = useState<DownloadProgress[]>([])
  const [loading, setLoading] = useState(false)
  const hubConnectionRef = useRef<signalR.HubConnection | null>(null)

  useEffect(() => {
    // Connect to SignalR for download updates
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`https://${serverAddress}/hub`)
      .build()

    connection.on('downloadCancelled', (cancelled: any) => {
      setDownloads(prev => prev.map(d =>
        d.fileName === cancelled.fileName
          ? { ...d, status: 'error', error: 'Cancelled by user' }
          : d
      ))
    })

    connection.start().catch(console.error)
    hubConnectionRef.current = connection

    loadFiles()
    // Poll for file updates every 5 seconds
    const interval = setInterval(loadFiles, 5000)
    return () => {
      clearInterval(interval)
      connection.stop()
    }
  }, [sessionId, serverAddress])

  const loadFiles = async () => {
    setLoading(true)
    try {
      const response = await fetch(`https://${serverAddress}/api/download/files`, {
        headers: {
          'session': sessionId
        }
      })

      if (response.ok) {
        const data = await response.json()
        setFiles(data)
      }
    } catch (err) {
      console.error('Failed to load files:', err)
    } finally {
      setLoading(false)
    }
  }

  const handleDownload = async (file: SharedFile) => {
    const downloadId = `${file.name}-${Date.now()}`
    setDownloads(prev => [...prev, {
      fileName: file.name,
      progress: 0,
      speed: '0 MB/s',
      status: 'downloading'
    }])

    try {
      await downloadFileWithProgress(file, downloadId)
    } catch (err) {
      setDownloads(prev => prev.map(d =>
        d.fileName === file.name
          ? { ...d, status: 'error', error: err instanceof Error ? err.message : 'Unknown error' }
          : d
      ))
    }
  }

  const downloadFileWithProgress = async (file: SharedFile, downloadId: string) => {
    const totalChunks = Math.ceil(file.size / CHUNK_SIZE)
    const chunks: Uint8Array[] = []

    for (let i = 0; i < totalChunks; i++) {
      const start = i * CHUNK_SIZE
      const end = Math.min(start + CHUNK_SIZE - 1, file.size - 1)

      const response = await fetch(
        `https://${serverAddress}/api/download/download?filePath=${encodeURIComponent(file.path)}`,
        {
          headers: {
            'session': sessionId,
            'Range': `bytes=${start}-${end}`
          }
        }
      )

      if (!response.ok) {
        throw new Error(`Download chunk ${i} failed`)
      }

      const chunk = await response.arrayBuffer()
      chunks.push(new Uint8Array(chunk))

      // Update progress
      const progress = ((i + 1) / totalChunks) * 100
      setDownloads(prev => prev.map(d =>
        d.fileName === file.name
          ? { ...d, progress }
          : d
      ))
    }

    // Combine chunks and download
    const blob = new Blob(chunks)
    const url = window.URL.createObjectURL(blob)
    const a = document.createElement('a')
    a.href = url
    a.download = file.name
    document.body.appendChild(a)
    a.click()
    window.URL.revokeObjectURL(url)
    document.body.removeChild(a)

    setDownloads(prev => prev.map(d =>
      d.fileName === file.name
        ? { ...d, progress: 100, speed: '0 MB/s', status: 'complete' }
        : d
    ))
  }

  const handleCancel = (download: DownloadProgress) => {
    if (hubConnectionRef.current) {
      hubConnectionRef.current.invoke('CancelDownload', sessionId, download.fileName)
    }
    setDownloads(prev => prev.filter(d => d.fileName !== download.fileName))
  }

  const handleClear = () => {
    setDownloads([])
  }

  const formatFileSize = (bytes: number) => {
    if (bytes < 1024) return `${bytes} B`
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
  }

  return (
    <div className="file-downloader">
      <button className="btn btn-secondary" onClick={loadFiles} disabled={loading}>
        {loading ? 'Loading...' : 'Refresh Files'}
      </button>

      {files.length === 0 && !loading && (
        <p className="no-files">No files shared from PC</p>
      )}

      {files.length > 0 && (
        <div className="file-list">
          {files.map((file, index) => (
            <div key={index} className="file-item">
              <div className="file-info">
                <span className="file-name">{file.name}</span>
                <span className="file-size">{formatFileSize(file.size)}</span>
              </div>
              <button
                className="btn btn-primary"
                onClick={() => handleDownload(file)}
              >
                Download
              </button>
            </div>
          ))}
        </div>
      )}

      {downloads.length > 0 && (
        <div className="download-list">
          <div className="download-header">
            <h4>Downloads</h4>
            <button className="btn btn-secondary" onClick={handleClear}>
              Clear
            </button>
          </div>
          {downloads.map((download, index) => (
            <div key={index} className="download-item">
              <div className="download-info">
                <span className="download-name">{download.fileName}</span>
                <span className={`download-status ${download.status}`}>
                  {download.status === 'downloading' && `${download.progress.toFixed(1)}%`}
                  {download.status === 'complete' && '✓ Complete'}
                  {download.status === 'error' && '✗ Error'}
                </span>
              </div>
              {download.status === 'downloading' && (
                <div className="download-actions-inline">
                  <button className="btn btn-danger btn-small" onClick={() => handleCancel(download)}>
                    Cancel
                  </button>
                </div>
              )}
              {download.status === 'downloading' && (
                <div className="progress-bar">
                  <div
                    className="progress-fill"
                    style={{ width: `${download.progress}%` }}
                  />
                </div>
              )}
              {download.status === 'error' && (
                <p className="error-text">{download.error}</p>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  )
}

export default FileDownloader
