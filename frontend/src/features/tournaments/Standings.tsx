import { ActionError } from '../ActionError'
import { useEffect, useRef, useState } from 'react'
import { AuthenticationError } from '../identity/api'
import { tournamentRequest, TournamentPermissionError } from './api'

type Row = { wins?: number; losses?: number; draws?: number; withdrawalRound?: number; playerId: string; displayName: string; position: number; points: number; formulaVersion?: number; tieBreakers?: { code: string; value: number; numerator: string; denominator: string }[] }
const criterion = (code: string) => code === 'OMWPercentage' ? 'OMW%' : code === 'BuchholzCut' ? 'Buchholz con descarte' : code
export function Standings({ tournamentId, onAccessLost }: { tournamentId: string; onAccessLost: () => void }) {
  const [rows, setRows] = useState<Row[] | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(true)
  const [reload, setReload] = useState(0)
  const lost = useRef(onAccessLost)
  useEffect(() => { lost.current = onAccessLost }, [onAccessLost])
  useEffect(() => {
    let active = true
    setBusy(true); setError(''); setRows(null)
    void tournamentRequest<Row[]>('/' + tournamentId + '/standings').then(result => {
      if (active) setRows(result)
    }).catch(cause => {
      if (!active) return
      if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) lost.current()
      else setError(cause instanceof Error ? cause.message : 'No se pudo consultar la tabla.')
    }).finally(() => { if (active) setBusy(false) })
    return () => { active = false }
  }, [tournamentId, reload])
  const hasRecord = rows?.[0]?.wins != null
  return <section className="live-standings" aria-label="Tabla de posiciones">
    <h4>Tabla de posiciones</h4>
    {busy && <p role="status">Consultando tabla…</p>}
    {error && <ActionError message={error} />}
    {rows?.length === 0 && <p>Todavía no hay posiciones.</p>}
    {rows && rows.length > 0 && <table>
      <thead><tr><th scope="col">Puesto</th><th scope="col">Jugador</th><th scope="col">Puntos</th>{hasRecord && <th className="tie-value" scope="col" title="Victorias, derrotas y empates">V-D-E</th>}{rows[0]?.tieBreakers?.map(t => <th className="tie-value" key={t.code} scope="col">{criterion(t.code)}</th>)}</tr></thead>
      <tbody>{rows.map(row => <tr key={row.playerId}><td>{row.position}</td><th scope="row">{row.displayName}{row.withdrawalRound && <small className="withdrawn">Retirado en ronda {row.withdrawalRound}</small>}</th><td>{row.points}</td>{hasRecord && <td className="tie-value" data-label="V-D-E">{row.wins}-{row.losses}-{row.draws}</td>}{row.tieBreakers?.map(t => <td className="tie-value" data-label={criterion(t.code)} key={t.code} title={`Valor exacto: ${t.numerator}/${t.denominator}`}>{t.code === 'OMWPercentage' ? `${(t.value * 100).toFixed(2)}%` : t.value}</td>)}</tr>)}</tbody>
    </table>}
    {hasRecord && <p>V-D-E · Victorias, derrotas y empates. El bye suma una victoria. El forfeit cuenta como victoria y derrota.</p>}
    {!busy && <button onClick={() => setReload(n => n + 1)}>{error ? 'Reintentar' : 'Consultar tabla'}</button>}
    {rows && rows.length > 0 && <p>Primero puntos, luego los desempates en orden. Si persiste la igualdad, se comparte puesto. {rows[0]?.formulaVersion === 0 ? 'Torneo histórico: clasificación solo por puntos, sin aplicar nuevas fórmulas.' : 'Valores mostrados redondeados; puestos calculados con valores exactos. Byes, forfeits y pendientes excluidos de los enfrentamientos de desempate.'}</p>}
  </section>
}
