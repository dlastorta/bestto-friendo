import { useState, type FormEvent } from 'react'

type Balance = { guestId: string; excluded: boolean; paid: number; share: number; sent: number; received: number; balance: number }
type Entry = { id: string; number: number; kind: 'Purchase' | 'Transfer' | 'Exclude' | 'Include' | 'Void'
  guestId: string; recipientId: string | null; amount: number; detail: string; participants: string[] | null
  voids: string | null; at: string; actorPlayerId: string }
type Transfer = { from: string; to: string; amount: number }
export type Accounts = { currency: string | null; total: number; pending: number; balances: Balance[]
  suggestions: Transfer[]; entries: Entry[] }
type Props = { accounts: Accounts; guests: { guestId: string | null; name: string; attended: boolean }[]
  purchases: boolean; writable: boolean; busy: boolean; save: (path: string, body: object) => Promise<void> }

const labels = { Purchase: 'Compra', Transfer: 'Transferencia', Exclude: 'Exclusión general', Include: 'Reincorporación general', Void: 'Anulación' }
const format = new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

export function SharedExpenses({ accounts, guests, purchases, writable, busy, save }: Props) {
  const [specific, setSpecific] = useState(false)
  const [transfer, setTransfer] = useState<Transfer>()
  const { balances, currency, total, pending, suggestions, entries } = accounts
  const money = (n: number) => format.format(n) + ' ' + (currency ?? '')
  const names = new Map(guests.map(g => [g.guestId, g.name]))
  function name(id: string) {
    const label = names.get(id)
    return guests.filter(g => g.name === label).length > 1
      ? label + ' · #' + (balances.findIndex(b => b.guestId === id) + 1) : label
  }
  const general = balances.filter(b => !b.excluded && guests.some(g => g.guestId === b.guestId && g.attended))
  const canceled = new Set(entries.map(e => e.voids))
  function form(path: string, command: (data: FormData) => object) {
    return (e: FormEvent<HTMLFormElement>) => {
      e.preventDefault()
      if (!busy) void save(path, command(new FormData(e.currentTarget)))
    }
  }
  function describe(e: Entry) {
    if (e.kind === 'Void') return 'Anulación de #' + entries.find(item => item.id === e.voids)?.number + ' · ' + e.detail
    if (e.kind === 'Purchase') return e.detail + ' · Pagó ' + name(e.guestId) + ' · ' + money(e.amount)
    if (e.kind === 'Transfer') return name(e.guestId) + ' → ' + name(e.recipientId!) + ' · ' + money(e.amount)
    return labels[e.kind] + ' · ' + name(e.guestId)
  }
  function movement(e: Entry) {
    return <li key={e.id}>
      <strong>#{e.number} · {describe(e)}</strong>
      {e.kind === 'Purchase' && <p>{e.participants ? 'Grupo fijo · ' + e.participants.map(name).join(', ') : 'Reparto general'}</p>}
      {writable && <details><summary>Anular {e.kind === 'Purchase' ? 'compra' : 'transferencia'} #{e.number}</summary>
        <form className="game-form" onSubmit={form('/voids', data => ({ entryId: e.id, reason: data.get('reason') }))}>
          <label>Motivo de anulación<input name="reason" required maxLength={500} /></label>
          <button disabled={busy}>Confirmar anulación</button>
        </form></details>}
    </li>
  }
  const active = entries.filter(e => !canceled.has(e.id))
  const debtors = balances.filter(b => b.balance < 0)
  const creditors = balances.filter(b => b.balance > 0)
  const options = (rows: Balance[]) => rows.map(b => <option key={b.guestId} value={b.guestId}>{name(b.guestId)}</option>)
  return <section className="shared-expenses" aria-label="Cuentas del tercer tiempo">
    <h4>Compras vigentes · {currency ? money(total) : 'Sin compras'}</h4>
    {pending > 0 && <p role="status">Falta repartir {money(pending)}. Marcá asistencia e incluí a alguien en el reparto general para calcular transferencias.</p>}
    {purchases ? <>
      <p>Reparto general · {general.length ? general.map(b => name(b.guestId)).join(', ') : 'Sin participantes'}</p>
      {writable && !guests.length && <p>Agregá invitados para registrar compras.</p>}
      {writable && guests.length > 0 && <>
        <form className="game-form" onSubmit={form('/purchases', data => ({
          detail: data.get('detail'), amount: Number(data.get('amount')), currency: currency ?? data.get('currency'),
          payer: data.get('payer'), participants: specific ? data.getAll('participant') : null,
        }))}>
          <label>Concepto<input name="detail" required maxLength={120} placeholder="Ej. Bebidas" /></label>
          {!currency && <label>Moneda del evento (queda fija)<input name="currency" required defaultValue="ARS" pattern="[A-Za-z]{3}" maxLength={3} /></label>}
          <label>Importe de la compra<input name="amount" required type="number" inputMode="decimal" min="0.01" step="0.01" /></label>
          <label>Quién pagó<select name="payer" required><option value="">Elegí un invitado</option>{options(balances)}</select></label>
          <label className="split-check"><input type="checkbox" checked={specific} onChange={e => setSpecific(e.target.checked)} />Elegir un grupo fijo para esta compra</label>
          {specific ? <fieldset><legend>Participantes de esta compra</legend>
            {balances.map(b => <label className="split-check" key={b.guestId}>
              <input type="checkbox" name="participant" value={b.guestId} />{name(b.guestId)}</label>)}
          </fieldset> : <small>Se reparte entre los presentes incluidos. Si cambia la asistencia, se recalculan todas las compras generales.</small>}
          <button disabled={busy}>Registrar compra</button>
        </form>
        <details><summary>Ajustar reparto general</summary>
          <p>Las exclusiones afectan todas las compras generales. Los grupos fijos y el crédito de quien pagó se mantienen.</p>
          {balances.map(b => <button key={b.guestId} disabled={busy} onClick={() => void save('/exclusions', { guestId: b.guestId, excluded: !b.excluded })}>
            {b.excluded ? 'Incluir a ' : 'Excluir a '}{name(b.guestId)}</button>)}
        </details>
      </>}
      <ul>{active.filter(e => e.kind === 'Purchase').map(movement)}</ul>
    </> : <>
      <h4>Transferencias sugeridas</h4>
      {!pending && !suggestions.length && <p>No hay saldos pendientes.</p>}
      {suggestions.map(s => <p key={s.from + s.to}>{name(s.from)} → {name(s.to)} · {money(s.amount)}
        {writable && <button disabled={busy} onClick={() => setTransfer(s)}>Cargar {name(s.from)} → {name(s.to)}</button>}</p>)}
      {writable && !pending && suggestions.length > 0 && <form key={transfer ? transfer.from + transfer.to : 'manual'} className="game-form"
        onSubmit={form('/transfers', data => ({ from: data.get('from'), to: data.get('to'), amount: Number(data.get('amount')) }))}>
        <small>Registrá solo pagos ya realizados. Podés cargar un monto parcial. La aplicación no mueve dinero.</small>
        <label>Quién transfirió<select required name="from" defaultValue={transfer?.from ?? ''}><option value="">Elegí quién pagó</option>{options(debtors)}</select></label>
        <label>Quién recibió<select required name="to" defaultValue={transfer?.to ?? ''}><option value="">Elegí quién cobró</option>{options(creditors)}</select></label>
        <label>Importe transferido<input name="amount" type="number" inputMode="decimal" required min="0.01" step="0.01" defaultValue={transfer?.amount} /></label>
        <button disabled={busy}>Registrar transferencia</button>
      </form>}
      <h4>Saldos individuales{pending > 0 && ' provisionales'}</h4>
      <ul>{balances.map(b => <li key={b.guestId}>
        <strong>{name(b.guestId)} · {b.balance > 0 ? 'Cobra ' : b.balance < 0 ? 'Debe ' : 'Al día '}{money(Math.abs(b.balance))}</strong>
        <p>Compró por {money(b.paid)} · Le toca {money(b.share)}</p>
        <small>Envió {money(b.sent)} · Recibió {money(b.received)}</small>
      </li>)}</ul>
      <h4>Transferencias registradas</h4>
      <ul>{active.filter(e => e.kind === 'Transfer').map(movement)}</ul>
    </>}
    <details><summary>Historial de cuentas</summary><ul>{entries.map(e => <li key={e.id}>
      #{e.number} · {describe(e)} {canceled.has(e.id) && '· Anulada'}
      {e.participants && <p>Grupo fijo · {e.participants.map(name).join(', ')}</p>}
      <small>{new Date(e.at).toLocaleString()} · actor {e.actorPlayerId}</small>
    </li>)}</ul></details>
  </section>
}
