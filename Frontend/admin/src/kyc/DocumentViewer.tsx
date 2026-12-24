import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { kyc } from '../api/endpoints'
import { Button } from '../components/Button'
import { Dialog } from '../components/Dialog'
import { InlineError, LoadingState } from '../components/States'
import styles from './Kyc.module.css'

/**
 * In-page document viewer (AD-03, NFR-SEC-005): a short-lived link fetched on open (each view is logged by the
 * server), zoom and rotate, no download button; closes the image when the link expires, with "Open again".
 */
export function DocumentViewer({ fileId, title, contentType, onClose }: {
  fileId: string; title: string; contentType?: string | null; onClose: () => void
}) {
  const [attempt, setAttempt] = useState(0)
  const link = useQuery({ queryKey: ['view-link', fileId, attempt], queryFn: () => kyc.viewLink(fileId), gcTime: 0, staleTime: Infinity, retry: false })
  const [zoom, setZoom] = useState(1)
  const [rotate, setRotate] = useState(0)
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [])
  const left = link.data?.expiresAtUtc ? Math.max(0, Math.floor((new Date(link.data.expiresAtUtc).getTime() - now) / 1000)) : null
  const expired = left === 0
  const isPdf = contentType === 'application/pdf'

  return (
    <Dialog open title={title} onClose={onClose} wide>
      <div className={styles.viewer}>
        <p className="muted">Your view of this document is logged.</p>
        <div className={styles.viewerStage} onContextMenu={(e) => e.preventDefault()}>
          {link.isLoading && <LoadingState rows={2} label="Opening the document" />}
          {link.error && <div><InlineError error={link.error} /><Button small onClick={() => setAttempt((a) => a + 1)}>Retry</Button></div>}
          {link.data?.url && !expired && (isPdf
            ? <iframe title={title} src={`${link.data.url}#toolbar=0`} />
            : <img src={link.data.url} alt={title} draggable={false} style={{ transform: `scale(${zoom}) rotate(${rotate}deg)` }} />)}
          {expired && (
            <div style={{ textAlign: 'center', color: '#fff' }}>
              <p>This link has expired.</p>
              <Button onClick={() => setAttempt((a) => a + 1)}>Open again</Button>
            </div>
          )}
        </div>
        <div className={styles.viewerBar}>
          <span className="muted">{left !== null && !expired ? `Link expires in ${Math.floor(left / 60)}:${String(left % 60).padStart(2, '0')}` : ''}</span>
          {!isPdf && (
            <span style={{ display: 'flex', gap: 8 }}>
              <Button small variant="secondary" onClick={() => setZoom((z) => Math.max(0.5, z - 0.25))} aria-label="Zoom out">−</Button>
              <Button small variant="secondary" onClick={() => setZoom(1)}>{Math.round(zoom * 100)}%</Button>
              <Button small variant="secondary" onClick={() => setZoom((z) => Math.min(3, z + 0.25))} aria-label="Zoom in">+</Button>
              <Button small variant="secondary" onClick={() => setRotate((r) => (r + 90) % 360)}>Rotate</Button>
            </span>
          )}
        </div>
      </div>
    </Dialog>
  )
}
