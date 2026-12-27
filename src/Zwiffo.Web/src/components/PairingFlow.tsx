import { useState, useEffect } from 'react'
import * as signalR from '@microsoft/signalr'
import CertificateTrustPrompt from './CertificateTrustPrompt'
import './PairingFlow.css'

interface PairingFlowProps {
  serverAddress: string
  token: string
  onSuccess: (sessionId: string) => void
  onCancel: () => void
}

function PairingFlow({ serverAddress, token, onSuccess, onCancel }: PairingFlowProps) {
  const [status, setStatus] = useState<'connecting' | 'waiting' | 'approved' | 'error' | 'cert-error'>('connecting')
  const [deviceName, setDeviceName] = useState('')
  const [error, setError] = useState('')

  useEffect(() => {
    // Get device name
    const userAgent = navigator.userAgent
    if (userAgent.includes('iPhone') || userAgent.includes('iPad')) {
      setDeviceName('iOS Device')
    } else if (userAgent.includes('Android')) {
      setDeviceName('Android Device')
    } else {
      setDeviceName('Mobile Device')
    }

    connectToServer()
  }, [])

  const connectToServer = async () => {
    try {
      const connection = new signalR.HubConnectionBuilder()
        .withUrl(`https://${serverAddress}/hub`, {
          skipNegotiation: false,
          transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.ServerSentEvents,
        })
        .configureLogging(signalR.LogLevel.Information)
        .build()

      // Ignore certificate errors for local development
      // In production, the user must trust the certificate
      connection.onclose(() => {
        setStatus('error')
        setError('Connection closed')
      })

      connection.onreconnecting(() => {
        setStatus('connecting')
      })

      await connection.start()
      setStatus('waiting')

      // Request pairing
      await connection.invoke('RequestPairing', token, deviceName)

      // Listen for approval (via polling the API since SignalR might not reach desktop)
      pollForApproval()
    } catch (err: any) {
      // Check if it's a certificate error
      if (err.message?.includes('certificate') || err.toString().includes('CERT')) {
        setStatus('cert-error')
      } else {
        setStatus('error')
        setError(err.message || 'Failed to connect')
      }
    }
  }

  const pollForApproval = async () => {
    const checkInterval = setInterval(async () => {
      try {
        // Check if pairing has been approved by PC
        // We'll call a different endpoint that checks if the token has been used
        const response = await fetch(`https://${serverAddress}/api/pairing/check-status?token=${token}`)

        if (response.ok) {
          const data = await response.json()
          if (data.approved && data.sessionId) {
            clearInterval(checkInterval)
            setStatus('approved')
            onSuccess(data.sessionId)
          }
        }
      } catch (err) {
        // Ignore polling errors
      }
    }, 2000)

    // Stop polling after 5 minutes
    setTimeout(() => clearInterval(checkInterval), 5 * 60 * 1000)
  }

  const handleDownloadCertificate = () => {
    window.location.href = `https://${serverAddress}/certificate`
  }

  return (
    <div className="pairing-flow">
      {status === 'cert-error' && (
        <CertificateTrustPrompt
          onContinue={() => {
            setStatus('connecting')
            connectToServer()
          }}
          onDownload={handleDownloadCertificate}
        />
      )}

      {status !== 'cert-error' && (
        <div className="card">
          <h2>Pairing with PC</h2>

          {status === 'connecting' && (
            <div className="status connecting">
              <div className="spinner"></div>
              <p>Connecting to PC...</p>
            </div>
          )}

          {status === 'waiting' && (
            <div className="status waiting">
              <div className="spinner"></div>
              <p>Waiting for approval on PC</p>
              <p className="subtext">Please approve this device on your PC</p>
            </div>
          )}

          {status === 'approved' && (
            <div className="status approved">
              <p className="success">✓ Successfully paired!</p>
            </div>
          )}

          {status === 'error' && (
            <div className="status error">
              <p className="error">✗ {error}</p>
              <button className="btn btn-secondary" onClick={onCancel} style={{ marginTop: '20px' }}>
                Back
              </button>
            </div>
          )}

          {status !== 'error' && status !== 'approved' && (
            <button className="btn btn-secondary" onClick={onCancel} style={{ marginTop: '20px' }}>
              Cancel
            </button>
          )}
        </div>
      )}
    </div>
  )
}

export default PairingFlow
