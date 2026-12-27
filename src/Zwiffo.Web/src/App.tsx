import { useState, useEffect } from 'react'
import QrScanner from './components/QrScanner'
import FileUploader from './components/FileUploader'
import FileDownloader from './components/FileDownloader'
import PairingFlow from './components/PairingFlow'
import './App.css'

function App() {
  const [sessionId, setSessionId] = useState<string | null>(null)
  const [serverAddress, setServerAddress] = useState<string | null>(null)
  const [pairingToken, setPairingToken] = useState<string | null>(null)
  const [view, setView] = useState<'pairing' | 'scanner' | 'pairing-flow' | 'files'>('pairing')
  const [isLoading, setIsLoading] = useState(true)

  useEffect(() => {
    // Check for session in localStorage
    const savedSession = localStorage.getItem('zwiffo_session')
    const savedAddress = localStorage.getItem('zwiffo_address')
    if (savedSession && savedAddress) {
      setSessionId(savedSession)
      setServerAddress(savedAddress)
      setView('files')
    }

    // Check for URL params (from QR code)
    const urlParams = new URLSearchParams(window.location.search)
    const qrData = urlParams.get('qr')
    if (qrData) {
      handleQrData(qrData)
    }

    setIsLoading(false)
  }, [])

  const handleQrData = (qrData: string) => {
    // Parse zwiffo://IP:5001/TOKEN
    const match = qrData.match(/zwiffo:\/\/([^:]+):(\d+)\/(.+)/)
    if (match) {
      const [, ip, port, token] = match
      setServerAddress(`${ip}:${port}`)
      setPairingToken(token)
      setView('pairing-flow')
    }
  }

  const handlePairingSuccess = (newSessionId: string) => {
    setSessionId(newSessionId)
    localStorage.setItem('zwiffo_session', newSessionId)
    if (serverAddress) {
      localStorage.setItem('zwiffo_address', serverAddress)
    }
    setView('files')
  }

  const handleDisconnect = () => {
    setSessionId(null)
    setServerAddress(null)
    setPairingToken(null)
    localStorage.removeItem('zwiffo_session')
    localStorage.removeItem('zwiffo_address')
    setView('pairing')
  }

  if (isLoading) {
    return (
      <div className="app">
        <div className="loading-screen">
          <div className="spinner"></div>
          <p>Loading Zwiffo...</p>
        </div>
      </div>
    )
  }

  return (
    <div className="app">
      <header className="app-header">
        <h1>Zwiffo</h1>
        <p className="subtitle">Local File Transfer</p>
      </header>

      <main className="app-main">
        {view === 'pairing' && (
          <div className="pairing-view">
            <div className="card">
              <h2>Connect to PC</h2>
              <p>Scan the QR code displayed on your PC</p>
              <button
                className="btn btn-primary"
                onClick={() => setView('scanner')}
                style={{ marginTop: '20px', padding: '16px 32px', fontSize: '18px' }}
              >
                Scan QR Code
              </button>
            </div>
          </div>
        )}

        {view === 'scanner' && (
          <QrScanner
            onScan={handleQrData}
            onCancel={() => setView('pairing')}
          />
        )}

        {view === 'pairing-flow' && serverAddress && pairingToken && (
          <PairingFlow
            serverAddress={serverAddress}
            token={pairingToken}
            onSuccess={handlePairingSuccess}
            onCancel={() => setView('pairing')}
          />
        )}

        {view === 'files' && sessionId && serverAddress && (
          <div className="files-view">
            <div className="card">
              <div className="files-header">
                <h2>File Transfer</h2>
                <button className="btn btn-secondary" onClick={handleDisconnect}>
                  Disconnect
                </button>
              </div>

              <div className="files-section">
                <h3>Upload to PC</h3>
                <FileUploader sessionId={sessionId} serverAddress={serverAddress} />
              </div>

              <div className="files-section">
                <h3>Download from PC</h3>
                <FileDownloader sessionId={sessionId} serverAddress={serverAddress} />
              </div>
            </div>
          </div>
        )}
      </main>
    </div>
  )
}

export default App
