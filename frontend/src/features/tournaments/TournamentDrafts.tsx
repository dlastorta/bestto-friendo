import { ActionError } from '../ActionError'
import { FormatFields, FormatEditor, readFormat } from './TournamentFormat'
import { Playoffs } from './Playoffs'
import { TournamentFinance } from './TournamentFinance'
import { ThirdTime } from './ThirdTime'
import { TournamentPublication } from './TournamentPublication'
import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { listGames, type Game } from '../games/api'
import { AuthenticationError } from '../identity/api'
import { tournamentRequest, TournamentPermissionError, type Tournament } from './api'
import { TournamentRulesEditor } from './TournamentRulesEditor'
import { TournamentParticipants } from './Registrations'
import { TournamentStart } from './TournamentStart'
import { TournamentMatches } from './TournamentMatches'
import { TournamentByes } from './TournamentByes'
import { SwissRounds } from './SwissRounds'
import { Standings } from './Standings'
import { TournamentLifecycle } from './TournamentLifecycle'

export function TournamentDrafts({ onAccessLost, manualOnly = false, hidePublication = manualOnly }: { hidePublication?: boolean; manualOnly?: boolean; onAccessLost: () => void }) {
  const [path, setPath] = useState(() => location.hash)
  const [, detailId, section, guestId] = path.startsWith('#torneos/') ? path.split('/') : []
  useEffect(() => {
    const change = () => setPath(location.hash)
    window.addEventListener('hashchange', change)
    return () => window.removeEventListener('hashchange', change)
  }, [])
  const [games, setGames] = useState<Game[]>([])
  const [tournaments, setTournaments] = useState<Tournament[]>([])
  const [selected, setSelected] = useState<Tournament | null>(null)
  const [name, setName] = useState('')
  const [gameId, setGameId] = useState('')
  const [filter, setFilter] = useState('')
  const [reload, setReload] = useState(0)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])

  const fail = useCallback((cause: unknown) => {
    if (!mounted.current) return
    if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) { onAccessLost(); return }
    setError(cause instanceof Error ? cause.message : 'No se pudo cargar la lista de torneos.')
  }, [onAccessLost])

  useEffect(() => {
    let active = true
    setLoading(true); setError('')
    Promise.all([
      listGames(), tournamentRequest<Tournament[]>(filter ? `?gameId=${encodeURIComponent(filter)}` : ''),
    ]).then(([catalog, drafts]) => {
      if (active) { setGames(catalog); setTournaments(drafts) }
    }).catch(cause => { if (active) fail(cause) })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [filter, reload, fail])

  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const format = readFormat(event.currentTarget)
    if (!format) { setError('Esperá la sugerencia y completá las rondas.'); return }
    setBusy(true); setError('')
    try {
      const result = await tournamentRequest<Tournament>('', { name, gameId, format })
      if (mounted.current) {
        location.hash = 'torneos/' + result.id; setName(''); setGameId(''); setFilter(''); setReload(value => value + 1)
      }
    } catch (cause) { fail(cause) }
    finally { if (mounted.current) setBusy(false) }
  }

  const [roundUpdate, setRoundUpdate] = useState(0)
  const [matchUpdate, setMatchUpdate] = useState(0)
  const [showCurrent, setShowCurrent] = useState(0)
  const [withdrawals, setWithdrawals] = useState<Record<string, number>>({})
  const [pending, setPending] = useState(0)
  const [retry, setRetry] = useState(0)
  useEffect(() => {
    setSelected(null)
    setPending(0); setWithdrawals({})
    setError('')
    if (!detailId) return
    if (!/^[a-zA-Z0-9-]+$/.test(detailId)) { setError('Enlace de torneo inválido.'); return }
    let active = true
    tournamentRequest<Tournament>('/' + detailId).then(value => {
      if (active) setSelected(value)
    }).catch(cause => { if (active) fail(cause) })
    return () => { active = false }
  }, [detailId, retry, fail])

  useEffect(() => { document.documentElement.scrollTop = 0 }, [path])
  const tabs = [
    ['general', 'General'], ['inscripciones', 'Inscripciones'],
    ...(selected?.status === 'Draft' ? [] : [['rondas', 'Rondas'], ['tabla', 'Clasificación'], ...(selected?.format?.topEight === false ? [] : [['playoffs', 'Playoffs']]), ['historial', 'Historial']]),
    ['finanzas', 'Finanzas'], ['tercer-tiempo', 'Tercer tiempo'],
  ]
  const tab = tabs.find(([key]) => key === section)?.[0] ?? 'general'
  const compact = tab === 'rondas' || tab === 'tabla'
  if (detailId) return <section className={compact ? 'tournaments-section organizer-live' : 'tournaments-section'}>
    <div className="section-heading">
      <a href="#torneos">{compact ? '← Mis torneos' : '← Volver a mis torneos'}</a>
      <button onClick={() => setRetry(value => value + 1)}>{compact ? 'Actualizar' : 'Recargar detalle del torneo'}</button>
    </div>
    {error ? <ActionError message={error} /> : !selected && <p role="status">Cargando torneo…</p>}
        {selected && <article className="tournament-detail" aria-labelledby="tournament-detail-heading">
          <h3 id="tournament-detail-heading">{compact ? selected.name : 'Detalle del torneo'}</h3>
          {compact && <select aria-label="Secciones del torneo" className="section-picker" value={tab}
            onChange={e => { location.hash = '#torneos/' + detailId + '/' + e.target.value }}>
            {tabs.map(([key, label]) => <option key={key} value={key}>{label}</option>)}
          </select>}
          {!compact && <dl><dt>Nombre</dt><dd>{selected.name}</dd><dt>Juego</dt><dd>{games.find(game => game.id === selected.gameId)?.name}</dd>
            <dt>Estado</dt><dd>{selected.status === 'Draft' ? 'Borrador' : selected.status === 'Finished' ? 'Finalizado' : selected.status === 'Correction' ? 'En corrección' : 'En curso'}</dd><dt>Visibilidad</dt><dd>{selected.publishedAt ? 'Publicado' : 'Privado'}</dd></dl>}
          <nav className="tournament-tabs" aria-label="Secciones del torneo">
            {tabs.map(([key, label]) => <a key={key} href={'#torneos/' + detailId + '/' + key}
              aria-current={tab === key ? 'page' : undefined}>{label}</a>)}
          </nav>
          {tab === 'general' && <>
          <TournamentStart key={`start-${selected.id}-${selected.status}-${selected.rulesVersion}-${selected.participationVersion}`} tournament={selected} onAccessLost={onAccessLost} onSaved={value => { setSelected(value); setReload(n => n + 1) }} />
          <FormatEditor key={`format-${selected.id}-${selected.rulesVersion}`} tournament={selected} onSaved={setSelected} onAccessLost={onAccessLost} />
          <TournamentRulesEditor key={`${selected.id}-${selected.rulesVersion}-${selected.status}`} tournament={{ ...selected, rules: selected.startedRules ?? selected.rules }} onSaved={setSelected} onAccessLost={onAccessLost} />
          <TournamentLifecycle key={`lifecycle-${selected.id}-${selected.status}`} tournament={selected} onAccessLost={onAccessLost} onSaved={value => { setSelected(value); setReload(n => n + 1) }} />
          {!hidePublication && <TournamentPublication key={`publication-${selected.id}-${selected.status}-${selected.publicationVersion}`} tournament={selected} onSaved={value => { setSelected(value); setReload(n => n + 1) }} onAccessLost={onAccessLost} />}
          </>}
          {tab === 'inscripciones' && <TournamentParticipants guestId={guestId} manualOnly={manualOnly} game={games.find(g => g.id === selected.gameId)} version={selected.participationVersion} onSaved={setSelected} key={`participants-${selected.id}-${selected.status}-${guestId}`} tournamentId={selected.id} status={selected.status} onAccessLost={onAccessLost} />}
          {tab === 'finanzas' && <TournamentFinance initiallyOpen key={`finance-${selected.id}`} tournamentId={selected.id} onAccessLost={onAccessLost} />}
          {tab === 'tercer-tiempo' && <ThirdTime initiallyOpen key={`third-time-${selected.id}`} tournamentId={selected.id} onAccessLost={onAccessLost} />}
          {(tab === 'rondas' || tab === 'historial') && <>
            <TournamentMatches withdrawals={withdrawals} showCurrent={showCurrent} autoLoad historyOnly={tab === 'historial'} onPending={setPending} locked={selected.hasPlayoff}
              onChange={() => setRoundUpdate(n => n + 1)} key={`matches-${selected.id}-${tab}-${matchUpdate}`}
              status={selected.status} tournamentId={selected.id} onAccessLost={onAccessLost} />
            <SwissRounds onWithdrawals={setWithdrawals} onReport={() => setShowCurrent(n => n + 1)} autoLoad historyOnly={tab === 'historial'} limit={selected.format?.swissRounds} locked={selected.hasPlayoff}
              pending={pending} onGenerated={() => setMatchUpdate(n => n + 1)}
              status={selected.status} key={`rounds-${selected.id}-${tab}-${roundUpdate}`} tournamentId={selected.id} onAccessLost={onAccessLost} />
            {tab === 'rondas' && !selected.hasPlayoff && <details><summary>Byes manuales</summary>
              <TournamentByes withdrawals={withdrawals} status={selected.status} key={`byes-${selected.id}-${roundUpdate}-${matchUpdate}`} tournamentId={selected.id} onAccessLost={onAccessLost} />
            </details>}
          </>}
          {(tab === 'playoffs' || (tab === 'historial' && selected.hasPlayoff)) && <Playoffs autoLoad historyOnly={tab === 'historial'}
            key={`playoffs-${selected.id}-${tab}`} tournamentId={selected.id} onAccessLost={onAccessLost} onSaved={setSelected} />}
          {tab === 'tabla' && <Standings key={`standings-${selected.id}`} tournamentId={selected.id} onAccessLost={onAccessLost} />}
        </article>}
  </section>

  return <section className="tournaments-section" aria-labelledby="tournaments-heading">
    <div className="section-heading"><div>
      <h2 id="tournaments-heading">Mis torneos</h2><p>Borradores privados: solo vos podés consultarlos.</p>
    </div><button type="button" disabled={busy || loading} onClick={() => setReload(value => value + 1)}>Recargar torneos</button></div>
    {error && <ActionError message={error} />}
    <div className="tournaments-layout">
      <div>
        <h3>Crear torneo</h3>
        <form className="game-form" onSubmit={event => void create(event)}>
          <label htmlFor="tournament-name">Nombre del torneo</label>
          <input minLength={2} maxLength={120} id="tournament-name" value={name} disabled={busy} required onChange={event => setName(event.target.value)} />
          <label htmlFor="tournament-game">Juego del torneo</label>
          <select id="tournament-game" value={gameId} disabled={busy} required onChange={event => setGameId(event.target.value)}>
            <option value="">Elegí un juego</option>{games.map(game => <option key={game.id} value={game.id}>{game.name}</option>)}
          </select>
          <FormatFields onAccessLost={onAccessLost} />
          <p>El torneo se creará en estado borrador.</p>
          <button type="submit" disabled={busy || loading}>{busy ? 'Procesando…' : 'Crear torneo'}</button>
        </form>
      </div>
      <div>
        <label htmlFor="tournament-filter">Filtrar torneos por juego</label>
        <select id="tournament-filter" value={filter} disabled={busy} onChange={event => { setFilter(event.target.value); setSelected(null) }}>
          <option value="">Todos los juegos</option>{games.map(game => <option key={game.id} value={game.id}>{game.name}</option>)}
        </select>
        {loading ? <p role="status">Cargando torneos…</p> : tournaments.length === 0 ? <p>No hay torneos para este filtro.</p> :
          <ul className="tournament-list">{tournaments.map(tournament => <li key={tournament.id}>
            <button type="button" disabled={busy} onClick={() => { location.hash = 'torneos/' + tournament.id }}>{tournament.name}</button>
            <span>{tournament.status === 'Draft' ? 'Borrador' : tournament.status === 'Finished' ? 'Finalizado' : tournament.status === 'Correction' ? 'En corrección' : 'En curso'} · {games.find(game => game.id === tournament.gameId)?.name}</span>
          </li>)}</ul>}
      </div>
    </div>
  </section>
}
