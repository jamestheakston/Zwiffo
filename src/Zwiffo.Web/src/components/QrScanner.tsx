import { useEffect, useRef, useState } from 'react'
import { Html5Qrcode } from 'html5-qrcode'
import './QrScanner.css'

interface QrScannerProps {
  onScan: (data: string) => void
  onCancel: () => void
}

function QrScanner({ onScan, onCancel }: QrScannerProps) {
  const scannerRef = useRef<Html5Qrcode | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const scanner = new Html5Qrcode('qr-reader')
    scannerRef.current = scanner

    const startScanner = async () => {
      try {
        await scanner.start(
          { facingMode: 'environment' },
          {
            fps: 10,
            qrbox: { width: 250, height: 250 }
          },
          (decodedText) => {
            onScan(decodedText)
            scanner.stop()
          },
          (errorMessage) => {
            // Ignore scanning errors (no QR code in frame)
          }
        )
      } catch (err) {
        setError('Unable to access camera. Please grant camera permissions.')
      }
    }

    startScanner()

    return () => {
      if (scannerRef.current) {
        scannerRef.current.stop().catch(console.error)
      }
    }
  }, [onScan])

  return (
    <div className="qr-scanner">
      <div className="card">
        <h2>Scan QR Code</h2>
        <p>Point your camera at the QR code on your PC</p>
        <div id="qr-reader" className="qr-reader-container"></div>
        {error && <p className="error">{error}</p>}
        <button className="btn btn-secondary" onClick={onCancel} style={{ marginTop: '20px' }}>
          Cancel
        </button>
      </div>
    </div>
  )
}

export default QrScanner
