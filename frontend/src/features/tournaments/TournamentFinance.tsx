import { ActionError } from '../ActionError'
import { safeFetch, failureMessage } from '../request'
import { useEffect, useState, type FormEvent } from 'react'
import { csrfHeaders } from '../identity/api'
import { TournamentBudget, type Budget } from './TournamentBudget'
import { ExpenseReceipts, type Receipt } from './ExpenseReceipts'

type Entry = { id: string; kind: string; amount: number; category: string; description: string; at: string;
  actorPlayerId: string; voidedAt: string | null; voidReason: string | null; receipts?: Receipt[] }
type Balance = { playerId: string; paid: number; exempt: number; due: number; credit: number }
type View = { enabled: boolean; currency: string | null; entryFee: number; version: number; income: number; expenses: number;
  cashBalance: number; participants: { displayName: string; balance: Balance }[]; entries: Entry[]; budget: Budget | null; budgetHistory: Budget[] }
class AccessLost extends Error {}
class ReadOnly extends Error {}

export function TournamentFinance({ tournamentId, onAccessLost, initiallyOpen = false }: { initiallyOpen?: boolean; tournamentId: string; onAccessLost: () => void }) {
  const [open, setOpen] = useState(initiallyOpen)
  const [view, setView] = useState<View | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [currency, setCurrency] = useState('ARS')
  const [fee, setFee] = useState('0')
  const [kind, setKind] = useState('Payment')
  const [player, setPlayer] = useState('')
  const [amount, setAmount] = useState('')
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [voidId, setVoidId] = useState('')
  const [reason, setReason] = useState('')
  const [refresh, setRefresh] = useState(0)
  async function request(path = '', body?: unknown, method = 'GET'): Promise<View> {
    const response = await safeFetch(`/api/tournaments/${tournamentId}/finance${path}`, {
      method, credentials: 'same-origin', cache: 'no-store',
      headers: body ? await csrfHeaders() : { Accept: 'application/json' },
      ...(body ? { body: JSON.stringify(body) } : {}),
    })
    const payload = await response.json().catch(() => ({}))
    if (response.status === 403 && payload.code === 'module_read_only') throw new ReadOnly(payload.message)
    if ([401, 403, 404].includes(response.status)) throw new AccessLost('Ya no tenés acceso a las finanzas de este torneo.')
    if (!response.ok) throw new Error(failureMessage(response, payload?.message ?? payload?.title))
    return payload as View
  }
  useEffect(() => {
    if (!open) return
    let active = true
    setBusy(true)
    void request().then(value => { if (active) { setView(value); setCurrency(value.currency ?? 'ARS'); setFee(String(value.entryFee)) } })
      .catch(cause => { if (active) { setView(null); setError((cause as Error).message); if (cause instanceof AccessLost) onAccessLost() } })
      .finally(() => { if (active) setBusy(false) })
    return () => { active = false }
    // The selected tournament is keyed by its parent; requests use its current identifier.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, tournamentId, refresh])
  async function save(path: string, body: object, method = 'POST') {
    setBusy(true); setError('')
    try {
      const updated = await request(path, { ...body, expectedVersion: view?.version ?? 0 }, method)
      setView(updated); setCurrency(updated.currency ?? 'ARS'); setFee(String(updated.entryFee))
      setAmount(''); setDescription(''); setVoidId(''); setReason('')
    }
    catch (cause) {
      setError((cause as Error).message)
      if (cause instanceof AccessLost) { setView(null); onAccessLost() }
      else if (cause instanceof ReadOnly) { setView(null); setRefresh(v => v + 1) }
    } finally { setBusy(false) }
  }
  const money = (value: number) => `${value.toFixed(2)} ${view?.currency ?? ''}`
  async function receiptRequest(entryId: string, receipt?: Receipt, file?: File, reason = ''): Promise<boolean> {
    setBusy(true); setError('')
    try {
      const headers = file ? { ...await csrfHeaders(), 'Content-Type': file.type || 'application/octet-stream',
        'X-Receipt-Name': encodeURIComponent(file.name), 'X-Receipt-Reason': encodeURIComponent(reason),
        'X-Finance-Version': String(view?.version ?? 0) } : undefined
      const response = await safeFetch(`/api/tournaments/${tournamentId}/finance/entries/${entryId}/receipts${receipt ? `/${receipt.id}` : ''}`, {
        method: file ? 'POST' : 'GET', credentials: 'same-origin', cache: 'no-store', headers, ...(file ? { body: file } : {}),
      })
      if (!response.ok) {
        const payload = await response.json().catch(() => ({}))
        if (response.status === 403 && payload.code === 'module_read_only') throw new ReadOnly(payload.message)
        if ([401, 403, 404].includes(response.status)) throw new AccessLost('Ya no tenés acceso al comprobante.')
        throw new Error(failureMessage(response, payload?.message ?? payload?.title))
      }
      if (receipt) {
        const url = URL.createObjectURL(await response.blob())
        const link = document.createElement('a'); link.href = url; link.download = receipt.fileName
        document.body.appendChild(link); link.click(); link.remove()
        setTimeout(() => URL.revokeObjectURL(url), 1000)
      } else setView(await response.json() as View)
      return true
    } catch (cause) {
      setError((cause as Error).message)
      if (cause instanceof AccessLost) { setView(null); onAccessLost() }
      else if (cause instanceof ReadOnly) { setView(null); setRefresh(v => v + 1) }
      return false
    } finally { setBusy(false) }
  }
  function record(event: FormEvent) {
    event.preventDefault()
    void save('/entries', { kind, playerId: kind === 'Expense' ? null : player, amount: Number(amount), category, description })
  }
  return <section aria-label="Finanzas del torneo">
    <h3>Finanzas del torneo</h3>
    <button onClick={() => { setOpen(true); setRefresh(v => v + 1) }} disabled={busy}>Consultar finanzas</button>
    {error && <ActionError message={error} />}
    {open && view && <>
      <p>{view.enabled ? 'Registro manual de pagos, exenciones y gastos.' : 'Módulo en solo lectura. La empresa proveedora debe habilitarlo para registrar cambios.'}</p>
      {view.currency && <p>Ingresos: {money(view.income)} · Gastos: {money(view.expenses)} · Saldo de caja: {money(view.cashBalance)}</p>}
      {view.enabled && view.entries.length === 0 && <form className="game-form" onSubmit={e => { e.preventDefault(); void save('', { currency, entryFee: Number(fee) }, 'PUT') }}>
        <label>Moneda del torneo<input required minLength={3} maxLength={3} pattern="[A-Za-z]{3}" value={currency} onChange={e => setCurrency(e.target.value)} /></label>
        <label>Precio de inscripción<input required type="number" min="0" max="1000000000" step="0.01" value={fee} onChange={e => setFee(e.target.value)} /></label>
        <p>Moneda y precio quedan fijos desde el primer movimiento, incluso si luego se anula.</p>
        <button disabled={busy}>Guardar configuración económica</button>
      </form>}
      <table><caption>Saldos individuales</caption><thead><tr><th>Jugador</th><th>Pagado</th><th>Exento</th><th>Deuda</th><th>Crédito</th></tr></thead>
        <tbody>{view.participants.map(p => <tr key={p.balance.playerId}><td>{p.displayName}</td><td>{money(p.balance.paid)}</td><td>{money(p.balance.exempt)}</td><td>{money(p.balance.due)}</td><td>{money(p.balance.credit)}</td></tr>)}</tbody></table>
      {view.currency && <TournamentBudget currency={view.currency} entryFee={view.entryFee} enabled={view.enabled} busy={busy}
        hasMovements={view.entries.length > 0} budget={view.budget ?? null} history={view.budgetHistory ?? []}
        onSave={body => save('/budget', body, 'PUT')} onApply={revision => save('/budget/apply-price', { expectedBudgetRevision: revision })} />}
      {view.enabled && view.currency && <form className="game-form" onSubmit={record}>
        <label>Tipo de movimiento<select value={kind} onChange={e => setKind(e.target.value)}><option value="Payment">Pago</option><option value="Exemption">Exención</option><option value="Expense">Gasto</option></select></label>
        {kind !== 'Expense' && <label>Jugador del movimiento<select required value={player} onChange={e => setPlayer(e.target.value)}><option value="">Elegí un inscripto</option>{view.participants.map(p => <option key={p.balance.playerId} value={p.balance.playerId}>{p.displayName}</option>)}</select></label>}
        <label>Importe<input required type="number" min="0.01" max="1000000000" step="0.01" value={amount} onChange={e => setAmount(e.target.value)} /></label>
        <label>Categoría<input required={kind === 'Expense'} maxLength={80} value={category} onChange={e => setCategory(e.target.value)} /></label>
        <label>Concepto<input required maxLength={300} value={description} onChange={e => setDescription(e.target.value)} /></label>
        <button disabled={busy}>Registrar movimiento</button>
      </form>}
      <h4>Historial de movimientos</h4>
      <ul>{view.entries.map(entry => <li key={entry.id}>{({ Payment: 'Pago', Exemption: 'Exención', Expense: 'Gasto' } as Record<string, string>)[entry.kind]}: {money(entry.amount)} · {entry.category} · {entry.description} · {new Date(entry.at).toLocaleString()} · actor {entry.actorPlayerId}
        {entry.voidedAt ? <p>Anulado: {entry.voidReason}</p> : view.enabled && <button disabled={busy} onClick={() => setVoidId(entry.id)}>Anular {entry.description}</button>}
        {entry.kind === 'Expense' && <ExpenseReceipts description={entry.description} receipts={entry.receipts ?? []}
          writable={view.enabled && !entry.voidedAt} busy={busy}
          onUpload={(file, reason) => receiptRequest(entry.id, undefined, file, reason)}
          onDownload={async receipt => { await receiptRequest(entry.id, receipt) }} />}
      </li>)}</ul>
      {voidId && view.enabled && <form className="game-form" onSubmit={e => { e.preventDefault(); void save(`/entries/${voidId}/void`, { reason }) }}>
        <label>Motivo de anulación<input required maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>
        <button disabled={busy}>Confirmar anulación</button><button type="button" onClick={() => setVoidId('')}>Cancelar</button>
      </form>}
    </>}
  </section>
}
