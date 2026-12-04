import { useEffect, useRef, useState } from 'react'
import { listGames, type Game } from './api'
import { taxonomyRequest, emptyTaxonomy, type Taxonomy } from './Taxonomy'

type Archetype = { archetypeId: string | null; name: string; registrations: number; popularity: number; wins: number; draws: number; losses: number; played: number; points: number }
type Report = { tournaments: { id: string; name: string; totalRegistrations: number; authorizedRegistrations: number; excludedRegistrations: number; winPoints: number; drawPoints: number; lossPoints: number; formats: { formatId: string | null; name: string; registrations: number; archetypes: Archetype[] }[] }[] }

export function Metagame() {
  const [games, setGames] = useState<Game[]>([])
  const [gameId, setGameId] = useState('')
  const [formatId, setFormatId] = useState('')
  const [tournamentId, setTournamentId] = useState('')
  const [taxonomy, setTaxonomy] = useState(emptyTaxonomy)
  const [report, setReport] = useState<Report | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const request = useRef<AbortController | null>(null)
  useEffect(() => { let active = true; listGames().then(g => { if (active) setGames(g) }).catch(() => { if (active) setError('No se pudo cargar juegos.') }); return () => { active = false; request.current?.abort() } }, [])
  useEffect(() => { let active = true; setTaxonomy(emptyTaxonomy); if (gameId) taxonomyRequest<Taxonomy>(gameId).then(t => { if (active) setTaxonomy(t) }).catch(() => { if (active) setError('No se pudo cargar formatos.') }); return () => { active = false } }, [gameId])
  async function load() {
    request.current?.abort(); const controller = new AbortController(); request.current = controller
    setReport(null); setBusy(true); setError('')
    try {
      const query = new URLSearchParams({ gameId }); if (formatId) query.set('formatId', formatId)
      const response = await fetch(`/api/public/metagame?${query}`, { credentials: 'omit', cache: 'no-store', signal: controller.signal })
      if (!response.ok) throw new Error('No se pudieron consultar las estadísticas.')
      const data = await response.json() as Report
      if (!controller.signal.aborted) setReport(data)
    } catch (cause) { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'No se pudo consultar.') }
    finally { if (!controller.signal.aborted) setBusy(false) }
  }
  function clear() { request.current?.abort(); setReport(null); setBusy(false); setError(''); setTournamentId('') }
  return <section className="metagame" aria-label="Metajuego"><h2>Metajuego</h2>
    <p>Solo torneos publicados y presentaciones autorizadas. Clasificación declarada por cada jugador al presentar su mazo. Popularidad dentro de cada formato y torneo. Resultados y puntos históricos del suizo por torneo; sin playoffs, byes, forfeits ni rondas anuladas.</p>
    <label>Juego del metajuego<select value={gameId} onChange={e => { clear(); setGameId(e.target.value); setFormatId('') }}><option value="">Elegí un juego</option>{games.map(g => <option key={g.id} value={g.id}>{g.name}</option>)}</select></label>
    <label>Formato del metajuego<select value={formatId} onChange={e => { clear(); setFormatId(e.target.value) }}><option value="">Todos, separados por formato</option>{taxonomy.formats.map(f => <option key={f.id} value={f.id}>{f.name}</option>)}</select></label>
    <button disabled={!gameId || busy} onClick={() => void load()}>Consultar metajuego</button>
    {busy && <p role="status">Consultando…</p>}{error && <p role="alert">{error}</p>}
    {report && <><label>Torneo del metajuego<select value={tournamentId} onChange={e => setTournamentId(e.target.value)}><option value="">Todos, separados por torneo</option>{report.tournaments.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
      {report.tournaments.length === 0 && <p>No hay torneos publicados para esta consulta.</p>}
      {report.tournaments.filter(t => !tournamentId || t.id === tournamentId).map(t => <article key={t.id}><h3>{t.name}</h3>
        <p>Cobertura del torneo: {t.authorizedRegistrations} de {t.totalRegistrations} inscripciones autorizadas; {t.excludedRegistrations} excluidas por privacidad. El filtro de formato se aplica solo a las autorizadas.</p>
        <p>Puntos históricos: victoria {t.winPoints}, empate {t.drawPoints}, derrota {t.lossPoints}.</p>
        {t.formats.length === 0 && <p>Sin presentaciones autorizadas para este formato.</p>}
        {t.formats.map(f => <section key={f.formatId ?? 'none'} aria-label={`Formato ${f.name}`}><h4>{f.name}</h4>
          <div className="metagame-table" tabIndex={0} role="region" aria-label={`Resultados ${f.name}`}><table><caption>Representación y rendimiento · {f.name}</caption><thead><tr><th>Arquetipo</th><th>Inscripciones</th><th>Popularidad</th><th>Victorias</th><th>Empates</th><th>Derrotas</th><th>Puntos jugados</th></tr></thead>
            <tbody>{f.archetypes.map(a => <tr key={a.archetypeId ?? 'none'}><th scope="row">{a.name}</th><td>{a.registrations}</td><td><meter min={0} max={100} value={a.popularity} aria-label={`Popularidad de ${a.name}`} /> {a.popularity.toFixed(1)}%</td><td>{a.wins}</td><td>{a.draws}</td><td>{a.losses}</td><td>{a.played ? a.points : 'Sin datos'}</td></tr>)}</tbody></table></div>
        </section>)}
      </article>)}
    </>}
  </section>
}
