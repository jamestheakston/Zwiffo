import { useState } from 'react'
import './CertificateTrustPrompt.css'

interface CertificateTrustPromptProps {
  onContinue: () => void
  onDownload: () => void
}

function CertificateTrustPrompt({ onContinue, onDownload }: CertificateTrustPromptProps) {
  const [showDetails, setShowDetails] = useState(false)

  return (
    <div className="cert-trust-prompt">
      <div className="card">
        <div className="cert-icon">🔒</div>
        <h2>Security Certificate</h2>
        <p className="warning">
          This connection uses a self-signed certificate. You need to trust it to continue.
        </p>

        {showDetails && (
          <div className="cert-details">
            <h3>Why is this safe?</h3>
            <ul>
              <li>The certificate was generated on your PC</li>
              <li>It's only used for local network transfers</li>
              <li>Your files never leave your local network</li>
              <li>You must approve each device that connects</li>
            </ul>

            <h3>How to trust the certificate</h3>
            <div className="platform-instructions">
              <div className="platform">
                <strong>iPhone/iPad:</strong>
                <ol>
                  <li>Tap "Download Certificate" below</li>
                  <li>Go to Settings → General → About → Certificate Trust Settings</li>
                  <li>Find "Zwiffo" and enable "Full Trust"</li>
                </ol>
              </div>
              <div className="platform">
                <strong>Android:</strong>
                <ol>
                  <li>Tap "Download Certificate" below</li>
                  <li>Go to Settings → Security → Encryption & credentials</li>
                  <li>Tap "Install from storage" and select the file</li>
                  <li>Name it "Zwiffo" and choose "VPN and apps"</li>
                </ol>
              </div>
            </div>
          </div>
        )}

        <div className="cert-actions">
          <button className="btn btn-secondary" onClick={() => setShowDetails(!showDetails)}>
            {showDetails ? 'Hide Details' : 'Show Details'}
          </button>
          <button className="btn btn-primary" onClick={onDownload}>
            Download Certificate
          </button>
          <button className="btn btn-primary" onClick={onContinue}>
            I've Trusted It - Continue
          </button>
        </div>

        <p className="note">
          Note: If you haven't trusted the certificate, the connection will fail.
        </p>
      </div>
    </div>
  )
}

export default CertificateTrustPrompt
