import { ActionError } from '../ActionError'
import { QuickResult } from './QuickResult'
import { useEffect, useRef, useState } from 'react'
import { AuthenticationError } from '../identity/api'
import { tournamentRequest, TournamentPermissionError, type Tournament } from './api'

type Result = { number: number; outcome: string; kind: string; reason: string; actorPlayerId: string; recordedAt: string }
type Match = { id: string; stage: number; slot: number; playerOneId: string; playerTwoId: string; version: number; winnerId: string | null; results: Result[] }
type Bracket = { id: string; revision: number; reason: string; createdAt: string; actorPlayerId: string; startedAt: string | null; seedOrder: string[]; sourcePositions: number[]; championId: string | null; matches: Match[] }
type View = { generationBlocker?: string | null; tournament: Tournament; participants: { playerId: string; displayName: string }[]; brackets: Bracket[] }
export type PublicPlayoffData = { seeds: string[]; championId: string | null; matches: { stage: number; slot: number; playerOneId: string; playerTwoId: string; winnerId: string | null; kind: string | null }[] }
const stageName = (stage: number) => stage === 1 ? 'Cuartos de final' : stage === 2 ? 'Semifinal' : 'Final'

export function PublicPlayoff({ data, name }: { data: PublicPlayoffData; name: (id: string) => string }) {
  const final = data.matches.find(m => m.stage === 3)
  const runnerUp = final?.winnerId ? (final.winnerId === final.playerOneId ? final.playerTwoId : final.playerOneId) : null
  return <section aria-label="Cuadro Top 8"><h2>Top 8</h2>
    {data.championId && <p>Campeón: <strong>{name(data.championId)}</strong></p>}
    {runnerUp && <p>Subcampeón: <strong>{name(runnerUp)}</strong></p>}
    <ol aria-label="Semillas del Top 8">{data.seeds.map(id => <li key={id}>{name(id)}</li>)}</ol>
    {data.matches.map(m => <p key={`${m.stage}-${m.slot}`}>{stageName(m.stage)} · {m.slot}: {name(m.playerOneId)} vs {name(m.playerTwoId)} · {m.winnerId ? `Ganó ${name(m.winnerId)}` : 'Pendiente'}{m.kind === 'Forfeit' && ' · Forfeit'}</p>)}
  </section>
}

export function Playoffs({ autoLoad, historyOnly, tournamentId, onAccessLost, onSaved }: {
  autoLoad?: boolean; historyOnly?: boolean; tournamentId: string; onAccessLost: () => void; onSaved: (t: Tournament) => void
}) {
  const [data, setData] = useState<View | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [reason, setReason] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  async function run(action: () => Promise<View>, save = false) {
    setBusy(true); setError('')
    try {
      const view = await action()
      if (mounted.current) { setData(view); setConfirmation(''); if (save) onSaved(view.tournament) }
    } catch (cause) {
      if (mounted.current) {
        if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) { setData(null); onAccessLost() }
        else setError(cause instanceof Error ? cause.message : 'No se pudo consultar el Top.')
      }
    } finally { if (mounted.current) setBusy(false) }
  }
  const load = () => run(() => tournamentRequest<View>(`/${tournamentId}/playoffs`))
  useEffect(() => { if (autoLoad) void load() }, [autoLoad])
  const bracket = data?.brackets[0]
  const final = bracket?.matches.find(m => m.stage === 3)
  const runnerUp = final?.winnerId ? (final.winnerId === final.playerOneId ? final.playerTwoId : final.playerOneId) : null
  const name = (id: string) => data?.participants.find(p => p.playerId === id)?.displayName ?? 'Jugador'
  function mutate(action: string, fields: object = {}) {
    if (!data) return
    void run(() => tournamentRequest<View>(`/${tournamentId}/playoffs/${action}`, {
      expectedLifecycleVersion: data.tournament.lifecycleVersion, expectedMatchesVersion: data.tournament.matchesVersion,
      expectedResultsVersion: data.tournament.resultsVersion, ...fields,
    }), true)
  }
  const canStructure = !historyOnly && data?.tournament.status === 'InProgress' && data.tournament.format?.topEight !== false
  const canRecord = canStructure || (!historyOnly && data?.tournament.status === 'Correction')
  return <section aria-label="Administrar Top 8"><h4>Playoffs / Top 8</h4>
    <p>Opcional: ocho clasificados por puntos y resistencia; sorteo auditado si persiste igualdad. Las eliminatorias no modifican los puntos del suizo.</p>
    <button disabled={busy} onClick={() => void load()}>Consultar / recargar Top 8</button>
    {error && <ActionError message={error} />}
    {data && <fieldset disabled={busy}>
      {canStructure && !bracket?.startedAt && <>
        <p>Generar el Top detiene nuevas rondas suizas. Antes de iniciarlo podés corregir resultados y regenerar el cuadro.</p>
        {bracket && <label>Motivo de regeneración<input maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>}
        {data.generationBlocker && <p>{data.generationBlocker}</p>}
        <button disabled={!!data.generationBlocker || !!bracket && !reason.trim()} onClick={() => setConfirmation('generate')}>{bracket ? 'Regenerar Top 8' : 'Generar Top 8'}</button>
        {bracket && <button onClick={() => setConfirmation('start')}>Iniciar Top 8</button>}
      </>}
      {canStructure && bracket?.startedAt && !bracket.matches.some(m => m.stage === 3) &&
        <>{bracket.matches.some(m => !m.winnerId) && <p>Completá los resultados pendientes antes de avanzar.</p>}
        <button disabled={bracket.matches.some(m => !m.winnerId)} onClick={() => setConfirmation('advance')}>Generar siguiente fase</button></>}
      {confirmation && <div role="group" aria-label="Confirmación del Top">
        <p>{confirmation === 'generate' ? 'Se sortearán las igualdades y se conservará el cuadro anterior en el historial.' : confirmation === 'start' ? 'El cuadro quedará fijo. Las correcciones del suizo ya no cambiarán sus jugadores.' : 'Los ganadores pasarán a la siguiente fase. Después no podrás cambiar quién ganó en esta fase.'}</p>
        <button onClick={() => mutate(confirmation, { reason })}>Confirmar operación del Top</button>
        <button onClick={() => setConfirmation('')}>Cancelar</button>
      </div>}
      {bracket && <>
        <p>Cuadro versión {bracket.revision} · {bracket.startedAt ? 'Iniciado' : 'Preparado'}</p>
        {bracket.championId && <p>Campeón: <strong>{name(bracket.championId)}</strong></p>}
        {runnerUp && <p>Subcampeón: <strong>{name(runnerUp)}</strong></p>}
        <ol aria-label="Semillas">{bracket.seedOrder.slice(0, 8).map(id => <li key={id}>{name(id)}</li>)}</ol>
        {bracket.matches.map(m => <article key={`${m.id}-${m.version}`}>
          <h5>{stageName(m.stage)} · {m.slot}: {name(m.playerOneId)} vs {name(m.playerTwoId)}</h5>
          <p>{m.winnerId ? `Ganó ${name(m.winnerId)}` : 'Resultado pendiente'}</p>
          {canRecord && bracket.startedAt && !m.winnerId && <QuickResult one={name(m.playerOneId)} two={name(m.playerTwoId)}
            stage={stageName(m.stage).toLowerCase()} submit={(outcome, kind) => mutate(`matches/${m.id}/result`, { outcome, kind, reason: '', expectedVersion: m.version })} />}
          {canRecord && bracket.startedAt && m.winnerId && <ResultForm match={m} name={name}
            lockedWinner={bracket.matches.some(next => next.stage > m.stage)}
            submit={fields => mutate(`matches/${m.id}/result`, fields)} />}

        </article>)}
      </>}
      {historyOnly && data.brackets.map(b => <details key={b.id}><summary>Auditoría del cuadro {b.revision}{b.id !== bracket?.id && ' (reemplazado)'}</summary>
        <p>{b.reason} · {b.actorPlayerId} · {new Date(b.createdAt).toLocaleString()}</p>
        <ol>{b.seedOrder.map((id, i) => <li key={id}>{name(id)} · puesto suizo {b.sourcePositions[i]}</li>)}</ol>
        {b.matches.map(m => <article key={m.id}><h5>{stageName(m.stage)}: {name(m.playerOneId)} vs {name(m.playerTwoId)}</h5>
          {m.results.map(r => <p key={r.number}>Versión {r.number} · Ganó {name(r.outcome === 'PlayerOneWin' ? m.playerOneId : m.playerTwoId)} · {r.kind} · {r.reason} · {r.actorPlayerId} · {new Date(r.recordedAt).toLocaleString()}</p>)}
        </article>)}
      </details>)}
    </fieldset>}
  </section>
}

function ResultForm({ match, name, lockedWinner, submit }: {
  match: Match; name: (id: string) => string; lockedWinner: boolean; submit: (fields: object) => void
}) {
  const [editing, setEditing] = useState(false)
  const current = match.results.at(-1)
  const [outcome, setOutcome] = useState(current?.outcome ?? '')
  const [kind, setKind] = useState(current?.kind ?? 'Played')
  const [reason, setReason] = useState('')
  if (!editing) return <button onClick={() => setEditing(true)}>Corregir resultado · {name(match.playerOneId)} vs {name(match.playerTwoId)}</button>
  return <form aria-label={`Resultado ${match.stage}-${match.slot}`} onSubmit={e => { e.preventDefault(); submit({ outcome, kind, reason, expectedVersion: match.version }) }}>
    <label>Ganador<select required disabled={lockedWinner} value={outcome} onChange={e => setOutcome(e.target.value)}>
      <option value="">Elegí ganador</option><option value="PlayerOneWin">{name(match.playerOneId)}</option><option value="PlayerTwoWin">{name(match.playerTwoId)}</option>
    </select></label>
    <label>Tipo<select value={kind} onChange={e => setKind(e.target.value)}><option value="Played">Jugada</option><option value="Forfeit">Forfeit</option></select></label>
    <label>Motivo de corrección<input required={match.version > 0} maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>
    {lockedWinner && <p>Ganador fijo: la siguiente fase ya fue generada.</p>}
    <button disabled={!reason.trim()}>Guardar resultado del Top</button>
    <button type="button" onClick={() => { setEditing(false); setReason(''); setOutcome(current?.outcome ?? ''); setKind(current?.kind ?? 'Played') }}>Cancelar corrección</button>
  </form>
}
