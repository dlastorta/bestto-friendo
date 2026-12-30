import { SharedExpenses, type Accounts } from './SharedExpenses'
import { ActionError } from '../ActionError'
import { safeFetch, failureMessage } from '../request'
import { useEffect, useState, type FormEvent } from 'react'
import { csrfHeaders } from '../identity/api'

type Revision = { id: string; number: number; guestId: string | null; name: string; place: string;
  scheduledAt: string | null; response: string | null; attended: boolean; reason: string; actorPlayerId: string; at: string }
type View = { enabled: boolean; version: number; event: Revision | null; guests: Revision[]; history: Revision[]; accounts?: Accounts }
const responses: Record<string, string> = { Yes: 'Sí', No: 'No', Unknown: 'No sabe', NoAnswer: 'No contesta' }
class AccessLost extends Error {}
class ReadOnly extends Error {}

export function ThirdTime({ tournamentId, onAccessLost, initiallyOpen = false }: { initiallyOpen?: boolean; tournamentId: string; onAccessLost: () => void }) {
  const [open, setOpen] = useState(initiallyOpen)
  const [view, setView] = useState<View | null>(null)
  const [page, setPage] = useState('Invitados')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [refresh, setRefresh] = useState(0)
  const [name, setName] = useState('')
  const [place, setPlace] = useState('')
  const [date, setDate] = useState('')
  const [eventReason, setEventReason] = useState('')
  const [guestId, setGuestId] = useState<string | null>(null)
  const [guestName, setGuestName] = useState('')
  const [response, setResponse] = useState('NoAnswer')
  const [attended, setAttended] = useState(false)
  const [reason, setReason] = useState('')
  async function request(path = '', body?: object, method = 'GET'): Promise<View> {
    const result = await safeFetch(`/api/tournaments/${tournamentId}/third-time${path}`, {
      method, credentials: 'same-origin', cache: 'no-store',
      headers: body ? await csrfHeaders() : { Accept: 'application/json' },
      ...(body ? { body: JSON.stringify(body) } : {}),
    })
    const payload = await result.json().catch(() => ({}))
    if (result.status === 403 && payload.code === 'module_read_only') throw new ReadOnly(payload.message)
    if ([401, 403, 404].includes(result.status)) throw new AccessLost('Ya no tenés acceso a este evento.')
    if (!result.ok) throw new Error(failureMessage(result, payload?.message))
    return payload as View
  }
  function accept(value: View) {
    setView(value); setName(value.event?.name ?? ''); setPlace(value.event?.place ?? '')
    const scheduled = value.event?.scheduledAt ? new Date(value.event.scheduledAt) : null
    setDate(scheduled ? new Date(scheduled.getTime() - scheduled.getTimezoneOffset() * 60000).toISOString().slice(0, 16) : '')
  }
  function clearGuest() { setGuestId(null); setGuestName(''); setResponse('NoAnswer'); setAttended(false); setReason('') }
  useEffect(() => {
    if (!open) return
    let active = true
    setBusy(true); setView(null)
    void request().then(value => { if (active) { accept(value); clearGuest(); setEventReason('') } })
      .catch(cause => { if (active) { setError((cause as Error).message); if (cause instanceof AccessLost) onAccessLost() } })
      .finally(() => { if (active) setBusy(false) })
    return () => { active = false }
    // Parent keys this component by tournament and unmounts it when access is lost.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, tournamentId, refresh])
  async function save(path: string, body: object, method: string) {
    setBusy(true); setError(''); setNotice('')
    try { accept(await request(path, { ...body, expectedVersion: view?.version ?? 0 }, method)); clearGuest(); setEventReason(''); setNotice('Cambios guardados.') }
    catch (cause) {
      setError((cause as Error).message)
      if (cause instanceof AccessLost) { setView(null); onAccessLost() }
      if (cause instanceof ReadOnly) { setView(null); setRefresh(v => v + 1) }
    } finally { setBusy(false) }
  }
  function saveEvent(event: FormEvent) {
    event.preventDefault()
    void save('', { name, place, scheduledAt: date ? new Date(date).toISOString() : null, reason: eventReason }, 'PUT')
  }
  function saveGuest(event: FormEvent) {
    event.preventDefault()
    void save(`/guests${guestId ? `/${guestId}` : ''}`, { name: guestName, response, attended, reason }, guestId ? 'PUT' : 'POST')
  }
  return <section aria-label="Tercer tiempo">
    <h3>Tercer tiempo</h3>
    <button onClick={() => setOpen(value => !value)}>{open ? 'Ocultar tercer tiempo' : 'Ver tercer tiempo'}</button>
    {open && <>
      {error && <ActionError message={error} />}
      <button disabled={busy} onClick={() => { setError(''); setNotice(''); setRefresh(v => v + 1) }}>Recargar evento</button>
      {busy && <p role="status">Procesando…</p>}
      {notice && <p role="status">{notice}</p>}
      {view && <>
        {!view.enabled && <p>Tercer tiempo en solo lectura. La empresa proveedora administra su habilitación.</p>}
        {view.event ? <p>{view.event.name} · {view.event.place || 'Lugar sin definir'} · {view.event.scheduledAt ? new Date(view.event.scheduledAt).toLocaleString() : 'Fecha sin definir'}</p>
          : <p>No hay un evento de tercer tiempo.</p>}
        {view.event && view.accounts && <div className="third-nav" role="group" aria-label="Secciones del tercer tiempo">
          {['Invitados', 'Compras', 'Saldos'].map(label => <button key={label} aria-pressed={page === label}
            onClick={() => { setPage(label); setNotice('') }}>{label}</button>)}
        </div>}
        {page !== 'Invitados' && view.accounts && view.event
          ? <SharedExpenses key={view.version} accounts={view.accounts} guests={view.guests} purchases={page === 'Compras'}
              writable={view.enabled} busy={busy} save={(path, body) => save(path, body, 'POST')} />
          : <>
        {view.enabled && <form className="game-form" onSubmit={saveEvent}>
          <label>Nombre del evento<input required maxLength={120} value={name} onChange={e => setName(e.target.value)} /></label>
          <label>Lugar<input maxLength={300} value={place} onChange={e => setPlace(e.target.value)} /></label>
          <label>Fecha y hora local<input type="datetime-local" value={date} onChange={e => setDate(e.target.value)} /></label>
          {view.event && <label>Motivo del cambio del evento<input required maxLength={500} value={eventReason} onChange={e => setEventReason(e.target.value)} /></label>}
          <button disabled={busy}>{view.event ? 'Guardar evento' : 'Crear evento'}</button>
        </form>}
        {view.event && <>
          <h4>Invitados</h4><p>Respuesta y asistencia se registran manualmente. No modifican la inscripción al torneo.</p>
          <ul>{view.guests.map(guest => <li key={guest.guestId}>
            {guest.name} · {responses[guest.response ?? 'NoAnswer']} · {guest.attended ? 'Asistencia confirmada' : 'Asistencia sin marcar'}
            {view.enabled && <button disabled={busy} onClick={() => { setGuestId(guest.guestId); setGuestName(guest.name); setResponse(guest.response ?? 'NoAnswer'); setAttended(guest.attended); setReason('') }}>Editar {guest.name}</button>}
          </li>)}</ul>
          {view.enabled && <form className="game-form" onSubmit={saveGuest}>
            <label>Nombre del invitado<input required maxLength={120} value={guestName} onChange={e => setGuestName(e.target.value)} /></label>
            <label>Respuesta<select value={response} onChange={e => setResponse(e.target.value)}>{Object.entries(responses).map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select></label>
            <label><input type="checkbox" checked={attended} onChange={e => setAttended(e.target.checked)} />Asistencia confirmada</label>
            {guestId && <label>Motivo del cambio del invitado<input required maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>}
            <button disabled={busy}>{guestId ? 'Guardar invitado' : 'Agregar invitado'}</button>
            {guestId && <button type="button" disabled={busy} onClick={clearGuest}>Cancelar edición del invitado</button>}
          </form>}
        </>}
        <details><summary>Historial del tercer tiempo</summary><ul>{view.history.map(item => <li key={item.id}>
          #{item.number} · {item.guestId ? 'Invitado' : 'Evento'}: {item.name} · {item.guestId ? `${responses[item.response ?? 'NoAnswer']} · ${item.attended ? 'Asistencia confirmada' : 'Asistencia sin marcar'}` : `${item.place} · ${item.scheduledAt ? new Date(item.scheduledAt).toLocaleString() : 'Fecha sin definir'}`} · {item.reason} · actor {item.actorPlayerId} · {new Date(item.at).toLocaleString()}
        </li>)}</ul></details>
        </>}
      </>}
    </>}
  </section>
}
