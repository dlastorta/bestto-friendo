import { QuickResult } from './QuickResult'
import { useEffect, useRef, useState } from 'react'
import { AuthenticationError } from '../identity/api'
import { tournamentRequest, TournamentPermissionError } from './api'

type Result = { number: number; outcome: string; kind: string; reason: string; actorPlayerId: string; recordedAt: string; playerOnePoints: number; playerTwoPoints: number }
type Match = { matchesVersion?: number; oneWithdrawalRound?: number; twoWithdrawalRound?: number; id: string; round: number; playerOneId: string; playerTwoId: string; version: number; result: Result | null; history?: Result[]; generatedRound?: number; advanceError?: string; nextAction?: string }
type Player = { playerId: string; displayName: string }

export function TournamentMatches({ withdrawals = {}, showCurrent, onPending, locked, autoLoad, historyOnly, onChange, tournamentId, status = 'InProgress', onAccessLost }: { withdrawals?: Record<string, number>; showCurrent?: number; onPending?: (n: number) => void; locked?: boolean; autoLoad?: boolean; historyOnly?: boolean; onChange?: () => void; tournamentId: string; status?: string; onAccessLost: () => void }) {
  const [view, setView] = useState<number | null>(null)
  useEffect(() => {
    if (!showCurrent) return
    setView(null); setSelected(null)
    heading.current?.focus()
  }, [showCurrent])
  const [lastSaved, setLastSaved] = useState<Match | null>(null)
  const [notice, setNotice] = useState('')
  const [next, setNext] = useState('')
  const heading = useRef<HTMLHeadingElement>(null)
  const alert = useRef<HTMLParagraphElement>(null)
  const [players, setPlayers] = useState<Player[]>([])
  const [matches, setMatches] = useState<Match[]>([])
  const [selected, setSelected] = useState<Match | null>(null)
  const [round, setRound] = useState('1')
  const [one, setOne] = useState('')
  const [two, setTwo] = useState('')
  const [outcome, setOutcome] = useState('')
  const [kind, setKind] = useState('Played')
  const [reason, setReason] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  const path = `/${tournamentId}/matches`
  const name = (id: string) => players.find(p => p.playerId === id)?.displayName ?? id
  function resultText(m: Match, r: Result) {
    return `${r.outcome === 'Draw' ? 'Empate' : `Ganó ${name(r.outcome === 'PlayerOneWin' ? m.playerOneId : m.playerTwoId)}`} · ${r.kind === 'Forfeit' ? 'Forfeit' : 'Jugada'} · ${r.playerOnePoints} / ${r.playerTwoPoints} puntos`
  }
  async function run(action: () => Promise<void>) {
    setBusy(true); setError('')
    try { await action() } catch (cause) {
      if (mounted.current) {
        if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) onAccessLost()
        else setError(cause instanceof Error ? cause.message : 'No se pudo completar la operación.')
      }
    } finally { if (mounted.current) setBusy(false) }
  }
  async function refresh() {
    const [list, participants] = await Promise.all([
      tournamentRequest<Match[]>(path), tournamentRequest<Player[]>(`/${tournamentId}/participants`),
    ])
    if (mounted.current) { setMatches(list); setPlayers(participants) }
  }
  useEffect(() => { if (autoLoad) void run(refresh) }, [autoLoad])
  useEffect(() => { if (error) alert.current?.focus() }, [error])
  const rounds = [...new Set(matches.map(m => m.round))].sort((a, b) => b - a)
  useEffect(() => { onPending?.(matches.filter(m => m.round === rounds[0] && !m.result).length) }, [matches, onPending])
  const current = view ?? rounds[0]
  const visible = matches.filter(m => m.round === current).sort((a, b) => Number(!!a.result) - Number(!!b.result))
  const pending = visible.filter(m => !m.result).length
  useEffect(() => { if (current && !historyOnly && !busy && !error && !selected && notice) heading.current?.focus() }, [current, historyOnly, busy, error, selected, notice])
  async function save(m: Match, outcome: string, kind: string, reason = '', withdrawals: string[] = []) {
    setNotice(''); setNext(''); setLastSaved(null)
    const updated = await tournamentRequest<Match>(`${path}/${m.id}/result`, { outcome, kind, reason, expectedVersion: m.version,
      ...(withdrawals.length ? { withdrawPlayerIds: withdrawals, expectedMatchesVersion: m.matchesVersion } : {}) })
    if (!mounted.current) return
    setSelected(null)
    setLastSaved(m.version === 0 ? updated : null)
    setMatches(list => list.map(item => item.id === updated.id ? updated : item))
    setNotice(updated.advanceError ? 'Resultado guardado. ' + updated.advanceError + ' Revisá las asignaciones y reintentá solo la generación.'
      : updated.generatedRound ? 'Resultado guardado. Se generó la ronda ' + updated.generatedRound + '.' : 'Resultado guardado.')
    setNext(updated.nextAction ?? '')
    if (updated.generatedRound) setView(updated.generatedRound)
    onChange?.()
    await refresh()
  }
  const editor = useRef<HTMLElement>(null)
  useEffect(() => { if (selected && !busy && !error) editor.current?.focus() }, [selected, busy, error])
  function select(match: Match) {
    setSelected(match); setOutcome(match.result?.outcome ?? ''); setKind(match.result?.kind ?? 'Played'); setReason('')
  }
  return <section aria-label="Partidas y resultados">
    {(!autoLoad || historyOnly) && <h4>Partidas y resultados</h4>}
    {busy && !matches.length && <p role="status">Cargando partidas…</p>}
    {error && <p role="alert" ref={alert} tabIndex={-1}>{error}</p>}
    <fieldset className="match-controls" disabled={busy}>
      {current && <>
        <h4 id="current-matches" ref={heading} tabIndex={-1}>Ronda {current} · {pending} de {visible.length} pendientes</h4>
        {notice && !historyOnly && <div className="result-notice">
          <p role="status">{notice}</p>
          {lastSaved && !selected && status !== 'Finished' && <button type="button" onClick={() => select(lastSaved)}>Deshacer</button>}
        </div>}
        {next === 'TopEight' && <a href={'#torneos/' + tournamentId + '/playoffs'}>Generar Top 8</a>}
        {next === 'Finish' && <a href={'#torneos/' + tournamentId + '/general'}>Finalizar torneo</a>}
        {rounds.length > 1 && <label>Ver ronda<select value={current} onChange={e => { setSelected(null); setView(Number(e.target.value)); setNotice('') }}>
          {rounds.map(n => <option value={n} key={n}>Ronda {n}</option>)}
        </select></label>}
      </>}
      <ul className="match-list">{visible.map(m => <li key={m.id}>
        <strong>{name(m.playerOneId)} vs {name(m.playerTwoId)}</strong>
        {m.oneWithdrawalRound === m.round && <p className="withdrawn">{name(m.playerOneId)} · Retirado en ronda {m.round}</p>}
        {m.twoWithdrawalRound === m.round && <p className="withdrawn">{name(m.playerTwoId)} · Retirado en ronda {m.round}</p>}
        <p>{m.result ? resultText(m, m.result) : 'Resultado pendiente'}</p>
        {!historyOnly && !m.result && status === 'InProgress' && <QuickResult one={name(m.playerOneId)} two={name(m.playerTwoId)}
          eligible={!locked && current === rounds[0] && m.matchesVersion != null ? [
            ...(!m.oneWithdrawalRound ? [{ id: m.playerOneId, name: name(m.playerOneId) }] : []),
            ...(!m.twoWithdrawalRound ? [{ id: m.playerTwoId, name: name(m.playerTwoId) }] : []),
          ] : []}
          instant draw stage={'la ronda ' + m.round} submit={(value, type, ids) => void run(() => save(m, value, type, '', ids))} />}
        {(historyOnly || (m.result && status !== 'Finished')) && <button onClick={() => void run(async () => {
          const detail = await tournamentRequest<Match>(`${path}/${m.id}`)
          if (mounted.current) select(detail)
        })}>{historyOnly ? 'Ver historial' : 'Corregir resultado'} · {name(m.playerOneId)} vs {name(m.playerTwoId)}</button>}
      </li>)}</ul>
      {selected && <article aria-label="Resultado de partida" tabIndex={-1} ref={editor}>
        <h5>{name(selected.playerOneId)} vs {name(selected.playerTwoId)} · Ronda {selected.round}</h5>
        {selected.round < rounds[0] && <p>Ya avanzó la ronda. Se conservan los cruces generados.</p>}
        {lastSaved?.id === selected.id && <p>Elegí el resultado correcto e indicá el motivo. El historial y los retiros se conservan.</p>}
        {selected.result && <p>{resultText(selected, selected.result)}</p>}
        {!historyOnly && status !== 'Finished' && <form onSubmit={event => { event.preventDefault(); void run(async () => {
          await save(selected, outcome, kind, reason)
        }) }}>
          <label>Resultado<select required value={outcome} onChange={e => setOutcome(e.target.value)}>
            <option value="">Elegí resultado</option><option value="PlayerOneWin">Gana {name(selected.playerOneId)}</option><option value="PlayerTwoWin">Gana {name(selected.playerTwoId)}</option><option value="Draw">Empate</option>
          </select></label>
          <label>Tipo de resultado<select value={kind} onChange={e => setKind(e.target.value)}><option value="Played">Partida jugada</option><option value="Forfeit">Forfeit / abandono de esta partida</option></select></label>
          <label>Motivo de la corrección o nota<input required={selected.version > 0} maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>
          <button disabled={!outcome || (selected.version > 0 && !reason.trim())}>{selected.version > 0 ? 'Corregir resultado' : 'Guardar resultado'}</button>
          <button type="button" onClick={() => setSelected(null)}>Cancelar corrección</button>
        </form>}
        {historyOnly && selected.history?.map(r => <details key={r.number}><summary>Versión {r.number} · {r.reason}</summary>
          <p>{resultText(selected, r)}</p><p>Registró {name(r.actorPlayerId)} · {new Date(r.recordedAt).toLocaleString()}</p>
        </details>)}
      </article>}
      <button onClick={() => void run(async () => { await refresh(); if (mounted.current) { setSelected(null); setLastSaved(null); setNotice('') } })}>Consultar partidas</button>
      {!locked && !historyOnly && status === 'InProgress' && <details><summary>Crear partida manual</summary><form onSubmit={event => { event.preventDefault(); void run(async () => {
        const match = await tournamentRequest<Match>(path, { round: Number(round), playerOneId: one, playerTwoId: two })
        if (mounted.current) { setView(match.round); onChange?.(); setSelected(null); setOne(''); setTwo('') }
        await refresh()
      }) }}>
        <label>Ronda<input type="number" min="1" step="1" required value={round} onChange={e => setRound(e.target.value)} /></label>
        <label>Jugador 1<select required value={one} onChange={e => setOne(e.target.value)}><option value="">Elegí jugador</option>{players.filter(p => !withdrawals[p.playerId] || withdrawals[p.playerId] >= Number(round)).map(p => <option key={p.playerId} value={p.playerId}>{p.displayName}</option>)}</select></label>
        <label>Jugador 2<select required value={two} onChange={e => setTwo(e.target.value)}><option value="">Elegí jugador</option>{players.filter(p => !withdrawals[p.playerId] || withdrawals[p.playerId] >= Number(round)).map(p => <option key={p.playerId} value={p.playerId}>{p.displayName}</option>)}</select></label>
        <button disabled={!one || !two}>Crear partida</button>
      </form></details>}
    </fieldset>
  </section>
}
