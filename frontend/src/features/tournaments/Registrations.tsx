import { ActionError } from '../ActionError'
import { useEffect, useRef, useState } from 'react'
import { AuthenticationError, csrfHeaders } from '../identity/api'
import { deckRequest, type DeckSummary } from '../decks/api'
import { tournamentRequest, TournamentPermissionError } from './api'
import type { Game } from '../games/api'
import type { Tournament } from './api'
import { safeFetch, failureMessage } from '../request'
import { Standings } from './Standings'

type Entry = { tournamentId: string; name: string; gameId: string; hasPresentedDeck: boolean }
type PresentedDeck = { name: string; listText: string; sourceRevision: number; number: number; reason: string; presentedAt: string; formatName?: string | null; archetypeName?: string | null }
type Detail = { tournamentId: string; hasPresentedDeck: boolean; deck: PresentedDeck | null; status: string; deckIsPublic: boolean; visibilityVersion: number }
type Invitation = { tournamentId: string; name: string; gameId: string; status: string }
type GuestDeck = { name: string; listText: string; factionIds: string[]; presentationVersion: number }

export async function registrationRequest<T>(path = '', body?: unknown): Promise<T> {
  const response = await safeFetch(`/api/registrations${path}`, {
    method: body === undefined ? 'GET' : 'POST', credentials: 'same-origin', cache: 'no-store',
    headers: body === undefined ? { Accept: 'application/json' } : await csrfHeaders(),
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  })
  if (response.status === 401) throw new AuthenticationError()
  if (!response.ok) {
    const error = await response.json().catch(() => ({})) as { message?: string; errors?: Record<string, string[]> }
    throw new Error(failureMessage(response, error?.message ?? Object.values(error?.errors ?? {}).flat()[0]))
  }
  return response.json() as Promise<T>
}

export function TournamentParticipants({ guestId, manualOnly = false, tournamentId, status = 'Draft', onAccessLost, game, version, onSaved }: {
  guestId?: string; manualOnly?: boolean; tournamentId: string; status?: string; onAccessLost: () => void
  game?: Game; version?: number; onSaved?: (value: Tournament) => void
}) {
  const [name, setName] = useState('')
  const [editing, setEditing] = useState('')
  const [message, setMessage] = useState('')
  const [link, setLink] = useState('')
  const [participants, setParticipants] = useState<{ playerId: string; displayName: string; hasPresentedDeck: boolean; isGuest?: boolean }[]>([])
  const [guestDeck, setGuestDeck] = useState<GuestDeck | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  async function run(action: () => Promise<void>) {
    setBusy(true); setError('')
    try { await action() } catch (cause) {
      if (mounted.current) {
        if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) onAccessLost()
        else setError(cause instanceof Error ? cause.message : 'No se pudo cargar.')
      }
    } finally { if (mounted.current) setBusy(false) }
  }
  async function refreshParticipants() {
    const result = await tournamentRequest<typeof participants>(`/${tournamentId}/participants`)
    if (mounted.current) setParticipants(result)
    return result
  }
  useEffect(() => {
    if (onSaved) void run(async () => {
      const result = await refreshParticipants()
      if (!mounted.current) return
      if (guestId && status === 'Draft' && result.some(p => p.playerId === guestId && p.isGuest && !p.hasPresentedDeck))
        setEditing(guestId)
    })
  }, [tournamentId])

  const deckName = useRef<HTMLInputElement>(null)
  useEffect(() => { if (!busy && editing && !error) deckName.current?.focus() }, [editing, busy, game, error])
  async function openDeck(playerId: string, presented: boolean) {
    setMessage('')
    const deck = presented ? await tournamentRequest<GuestDeck>(`/${tournamentId}/guests/${playerId}/deck`) : null
    if (!mounted.current) return
    setGuestDeck(deck)
    setEditing(playerId)
  }
  async function save(path: string, data: object, success: string, method = 'POST') {
    setMessage('')
    const updated = await tournamentRequest<Tournament>(`/${tournamentId}/guests${path}`, {
      ...data, expectedParticipationVersion: version,
    }, method)
    if (!mounted.current) return
    onSaved?.(updated)
    if (!path) setName('')
    setGuestDeck(null)
    setEditing('')
    setMessage(success)
    await refreshParticipants()
  }
  return <section aria-label="Inscripciones del torneo">
    {status === 'Draft' && onSaved && <form className="game-form" onSubmit={event => {
      event.preventDefault()
      void run(() => save('', { displayName: name }, 'Invitado inscripto. Cargá su mazo antes de iniciar.'))
    }}>
      <h3>Inscribir sin cuenta</h3>
      <label>Nombre o apodo<input required minLength={2} maxLength={80} value={name} disabled={busy}
        onChange={event => setName(event.target.value)} /></label>
      <button disabled={busy || version === undefined}>Inscribir invitado</button>
    </form>}
    {message && <p role="status">{message} <a href={'#torneos/' + tournamentId + '/general'}>Revisar inicio del torneo</a></p>}
    <h4>Inscripciones</h4>
    {!manualOnly && <p>Compartí el enlace con los jugadores. Solo ellos pueden ver sus listas.</p>}
    {error && <ActionError message={error} />}
    {!manualOnly && <button disabled={busy || status !== 'Draft'} onClick={() => void run(async () => {
      const result = await tournamentRequest<{ token: string }>(`/${tournamentId}/registration-link`, {})
      if (mounted.current) setLink(`${window.location.origin}/#inscripcion=${result.token}`)
    })}>Obtener enlace de inscripción</button>}
    {link && <label>Enlace de inscripción<input readOnly value={link} /></label>}
    <button disabled={busy} onClick={() => void run(async () => { await refreshParticipants() })}>Consultar inscriptos</button>
    <ul className="tournament-list">{participants.map(p => <li key={p.playerId}>
      {p.displayName} · {p.hasPresentedDeck ? 'Mazo presentado' : 'Mazo pendiente'}{p.isGuest && ' · Invitado'}
      {status === 'Draft' && p.isGuest && game && (
        editing !== p.playerId ? <button disabled={busy} onClick={() => void run(() => openDeck(p.playerId, p.hasPresentedDeck))}>
          {p.hasPresentedDeck ? 'Editar mazo de ' : 'Cargar mazo de '}{p.displayName}</button> :
          <form className="game-form" onSubmit={event => {
            event.preventDefault()
            const data = new FormData(event.currentTarget)
            void run(() => save('/' + p.playerId + '/deck', {
              name: data.get('name'), listText: data.get('list'), factionIds: data.getAll('faction'),
              ...(guestDeck && { reason: data.get('reason'), expectedPresentationVersion: guestDeck.presentationVersion }),
            }, guestDeck ? 'Mazo actualizado. Se conservó la presentación anterior.' : 'Mazo presentado.', guestDeck ? 'PUT' : 'POST'))
          }}>
            <label>Nombre del mazo<input ref={deckName} name="name" defaultValue={guestDeck?.name} required minLength={2} maxLength={120} /></label>
            <fieldset><legend>Facciones ({game.minimumFactions} a {game.maximumFactions})</legend>
              {game.factions.filter(f => !f.disabled).map(f => <label key={f.id}>
                <input type="checkbox" name="faction" value={f.id} defaultChecked={guestDeck?.factionIds.includes(f.id)} /> {f.name}</label>)}
              {game.factions.filter(f => f.disabled && guestDeck?.factionIds.includes(f.id)).map(f =>
                <p key={f.id}>{f.name} está inactiva y se quitará al guardar.</p>)}
            </fieldset>
            <label>Lista de cartas<textarea name="list" defaultValue={guestDeck?.listText} rows={6} /></label>
            {guestDeck && <label>Motivo de la corrección<input name="reason" required maxLength={500} /></label>}
            <p>La lista es privada. Podés editar el mazo hasta que empiece el torneo.</p>
            <button disabled={busy}>{guestDeck ? 'Guardar cambios del mazo' : 'Presentar mazo del invitado'}</button>
            <button type="button" disabled={busy} onClick={() => { setEditing(''); setGuestDeck(null) }}>Cancelar</button>
          </form>
      )}
    </li>)}</ul>
  </section>
}

export function Registrations({ onSessionExpired }: { onSessionExpired: () => void }) {
  const [token, setToken] = useState(() => new URLSearchParams(window.location.hash.slice(1)).get('inscripcion') ?? '')
  const [invitation, setInvitation] = useState<Invitation | null>(null)
  const [entries, setEntries] = useState<Entry[]>([])
  const [selected, setSelected] = useState<Detail | null>(null)
  const [decks, setDecks] = useState<DeckSummary[]>([])
  const [deckId, setDeckId] = useState('')
  const [reason, setReason] = useState('')
  const [history, setHistory] = useState<PresentedDeck[]>([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  useEffect(() => {
    const changed = () => { setToken(new URLSearchParams(window.location.hash.slice(1)).get('inscripcion') ?? ''); setInvitation(null) }
    window.addEventListener('hashchange', changed)
    return () => window.removeEventListener('hashchange', changed)
  }, [])
  async function run(action: () => Promise<void>) {
    setBusy(true); setError('')
    try { await action() } catch (cause) {
      if (mounted.current) {
        if (cause instanceof AuthenticationError) onSessionExpired()
        else setError(cause instanceof Error ? cause.message : 'No se pudo cargar.')
      }
    } finally { if (mounted.current) setBusy(false) }
  }
  const [initialLoading, setInitialLoading] = useState(true)
  useEffect(() => {
    let active = true
    registrationRequest<Entry[]>().then(result => {
      if (active) setEntries(result)
    }).catch(cause => {
      if (!active) return
      if (cause instanceof AuthenticationError) onSessionExpired()
      else setError('No se pudieron cargar tus inscripciones.')
    }).finally(() => { if (active) setInitialLoading(false) })
    return () => { active = false }
  }, [onSessionExpired])

  async function refresh() {
    const result = await registrationRequest<Entry[]>()
    if (mounted.current) setEntries(result)
  }
  async function open(entry: Entry) {
    setSelected(null); setDecks([]); setDeckId(''); setReason(''); setHistory([])
    const [detail, available] = await Promise.all([
      registrationRequest<Detail>(`/${entry.tournamentId}`), deckRequest<DeckSummary[]>(`?gameId=${entry.gameId}`),
    ])
    if (mounted.current) { setSelected(detail); setDecks(available) }
  }
  return <section className="tournaments-section" aria-label="Mis inscripciones">
    <h2>Mis inscripciones</h2>
    <p>Podés inscribirte sin mazo. Debés presentarlo antes del inicio; solo vos podés ver su lista.</p>
    {error && <ActionError message={error} />}
    <fieldset disabled={busy}>
      <label>Código del enlace<input value={token} onChange={e => { setToken(e.target.value); setInvitation(null) }} /></label>
      <button disabled={!token} onClick={() => void run(async () => {
        const result = await registrationRequest<Invitation>(`/invite/${encodeURIComponent(token)}`)
        if (mounted.current) setInvitation(result)
      })}>Consultar invitación</button>
      {invitation && <div><h3>{invitation.name}</h3><button disabled={invitation.status !== 'Draft'} onClick={() => void run(async () => {
        await registrationRequest(`/invite/${encodeURIComponent(token)}`, {})
        await refresh()
        if (mounted.current) setInvitation(null)
      })}>Inscribirme</button></div>}
      <button disabled={initialLoading} onClick={() => void run(refresh)}>Recargar mis inscripciones</button>
      {initialLoading ? <p role="status">Cargando inscripciones…</p> : !error && !entries.length && <p>Todavía no tenés inscripciones.</p>}
      <ul>{entries.map(entry => <li key={entry.tournamentId}>
        <button onClick={() => void run(() => open(entry))}>{entry.name}</button> · {entry.hasPresentedDeck ? 'Mazo presentado' : 'Mazo pendiente'}
      </li>)}</ul>
      {selected && <article aria-label="Mi presentación">
        {selected.status !== 'Draft' && <Standings key={selected.tournamentId} tournamentId={selected.tournamentId} onAccessLost={onSessionExpired} />}
        {selected.deck && <><h3>{selected.deck.name}</h3><p>Presentación {selected.deck.number} · Revisión de origen: {selected.deck.sourceRevision}</p><pre>{selected.deck.listText}</pre></>}
        {selected.deck && <p>{selected.deck.formatName ?? 'Sin formato'} · {selected.deck.archetypeName ?? 'Sin clasificar'} · Declarado por vos al presentar.</p>}
        {selected.status !== 'Draft' ? <p>El torneo comenzó: la presentación está bloqueada.</p> : <>
          <label>Mazo a presentar<select value={deckId} onChange={e => setDeckId(e.target.value)}>
            <option value="">Elegí un mazo propio</option>{decks.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select></label>
          <p>Se guardará una copia. Editar tu biblioteca después no la cambia. Los reemplazos conservan las presentaciones anteriores.</p>
          {selected.deck && <label>Motivo del reemplazo<input value={reason} maxLength={500} onChange={e => setReason(e.target.value)} /></label>}
          <button disabled={!deckId || (selected.deck !== null && !reason.trim())} onClick={() => void run(async () => {
            const result = await registrationRequest<Detail>(`/${selected.tournamentId}/deck${selected.deck ? '/replace' : ''}`, {
              deckId, expectedDeckVersion: decks.find(d => d.id === deckId)?.version,
              ...(selected.deck ? { expectedPresentationVersion: selected.deck.number, reason } : {}),
            })
            if (mounted.current) { setSelected(result); setReason(''); setHistory([]) }
            await refresh()
          })}>{selected.deck ? 'Reemplazar presentación' : 'Presentar mazo'}</button>
        </>}
        {selected.deck && <section aria-label="Visibilidad de mi presentación">
          <p>{selected.deckIsPublic ? 'Autorizaste publicar esta presentación si el organizador publica el torneo.' : 'Tu presentación es privada. Solo vos podés autorizar su publicación.'}</p>
          <p>La autorización incluye el nombre, la lista y la clasificación presentada para estadísticas públicas, sin dar acceso a tu biblioteca. Podés retirarla cuando quieras.</p>
          <button onClick={() => void run(async () => {
            const result = await registrationRequest<Detail>(`/${selected.tournamentId}/deck/visibility`, {
              visible: !selected.deckIsPublic, snapshotNumber: selected.deck!.number, expectedVersion: selected.visibilityVersion,
            })
            if (mounted.current) setSelected(result)
          })}>{selected.deckIsPublic ? 'Retirar autorización pública de mi presentación' : 'Autorizar publicación de esta presentación'}</button>
        </section>}
        <button onClick={() => void run(async () => {
          const result = await registrationRequest<PresentedDeck[]>(`/${selected.tournamentId}/deck/history`)
          if (mounted.current) setHistory(result)
        })}>Ver historial de presentaciones</button>
        {history.map(s => <details key={s.number}><summary>Presentación {s.number} · {s.reason}</summary><p>{s.name} · {new Date(s.presentedAt).toLocaleString()}</p><pre>{s.listText}</pre></details>)}
      </article>}
    </fieldset>
  </section>
}
