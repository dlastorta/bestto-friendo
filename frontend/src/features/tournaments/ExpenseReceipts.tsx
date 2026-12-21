import { ActionError } from '../ActionError'
import { useState, type FormEvent } from 'react'

export type Receipt = { id: string; revision: number; fileName: string; size: number; reason: string; actorPlayerId: string; at: string }
export function ExpenseReceipts({ description, receipts, writable, busy, onUpload, onDownload }: {
  description: string; receipts: Receipt[]; writable: boolean; busy: boolean;
  onUpload: (file: File, reason: string) => Promise<boolean>; onDownload: (receipt: Receipt) => Promise<void>
}) {
  const [file, setFile] = useState<File | null>(null)
  const [reason, setReason] = useState('')
  const [error, setError] = useState('')
  const [inputKey, setInputKey] = useState(0)
  async function upload(event: FormEvent) {
    event.preventDefault(); setError('')
    if (!file) return
    if (!file.size || file.size > 5 * 1024 * 1024) { setError('Elegí un archivo de hasta 5 MB, no vacío.'); return }
    if (await onUpload(file, reason)) { setFile(null); setReason(''); setInputKey(k => k + 1) }
  }
  return <section aria-label={`Comprobantes de ${description}`}>
    <h5>Comprobantes de {description}</h5>
    {receipts.length === 0 ? <p>Sin comprobante.</p> : <ul>{receipts.map((r, index) => <li key={r.id}>
      Revisión {r.revision}{index === 0 ? ' (vigente)' : ' (anterior)'} · {(r.size / 1024).toFixed(1)} KB · {new Date(r.at).toLocaleString()} · actor {r.actorPlayerId}
      {r.reason && <p>Motivo: {r.reason}</p>}
      <button disabled={busy} onClick={() => void onDownload(r)}>Descargar {r.fileName} (rev. {r.revision})</button>
    </li>)}</ul>}
    {writable && <form className="game-form" onSubmit={e => void upload(e)}>
      <label>Archivo del comprobante<input key={inputKey} required type="file" accept=".pdf,.jpg,.jpeg,.png" disabled={busy}
        onChange={e => setFile(e.target.files?.[0] ?? null)} /></label>
      <p>PDF, JPG o PNG, hasta 5 MB. Reemplazar conserva las versiones anteriores.</p>
      <label>Motivo del comprobante<input required={receipts.length > 0} maxLength={500} value={reason} disabled={busy} onChange={e => setReason(e.target.value)} /></label>
      {error && <ActionError message={error} />}
      <button disabled={busy || !file}>{receipts.length ? 'Reemplazar comprobante' : 'Adjuntar comprobante'}</button>
    </form>}
  </section>
}
