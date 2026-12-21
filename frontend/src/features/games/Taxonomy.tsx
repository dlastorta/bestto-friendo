import { ActionError } from '../ActionError'
import { safeFetch, failureMessage } from '../request'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { csrfHeaders, AuthenticationError } from '../identity/api'
import { listGames, type Game } from './api'

export type Taxonomy = { formats: { id: string; name: string }[]; archetypes: { id: string; name: string; formatId: string | null }[] }
export const emptyTaxonomy: Taxonomy = { formats: [], archetypes: [] }
export async function taxonomyRequest<T>(gameId: string, path = '', body?: unknown): Promise<T> {
  const response = await safeFetch(`/api/games/${gameId}/taxonomy${path}`, {
    method: body ? 'POST' : 'GET', credentials: body ? 'same-origin' : 'omit', cache: 'no-store',
    ...(body ? { headers: await csrfHeaders(), body: JSON.stringify(body) } : {}),
  })
  if (response.status === 401 || response.status === 403) throw new AuthenticationError()
  if (!response.ok) {
    const error = await response.json().catch(() => ({})) as { message?: string }
    throw new Error(failureMessage(response, error?.message))
  }
  return response.json() as Promise<T>
}

export function ClassificationFields({ gameId, formatId, archetypeId, onChange }: {
  gameId: string; formatId: string; archetypeId: string; onChange: (format: string, archetype: string) => void
}) {
  const [data, setData] = useState(emptyTaxonomy)
  const [error, setError] = useState('')
  useEffect(() => {
    let active = true
    setData(emptyTaxonomy); setError('')
    if (gameId) taxonomyRequest<Taxonomy>(gameId).then(value => { if (active) setData(value) })
      .catch(() => { if (active) setError('No se pudo cargar la clasificación. Recargá antes de cambiarla.') })
    return () => { active = false }
  }, [gameId])
  return <fieldset><legend>Clasificación opcional</legend>
    {error && <ActionError message={error} />}
    <label>Formato del mazo<select value={formatId} disabled={!gameId || !!error} onChange={e => onChange(e.target.value, '')}>
      <option value="">Sin formato</option>{data.formats.map(f => <option key={f.id} value={f.id}>{f.name}</option>)}
    </select></label>
    <label>Arquetipo del mazo<select value={archetypeId} disabled={!gameId || !!error} onChange={e => onChange(formatId, e.target.value)}>
      <option value="">Sin clasificar</option>{data.archetypes.filter(a => !a.formatId || a.formatId === formatId).map(a => <option key={a.id} value={a.id}>{a.name}</option>)}
    </select></label>
  </fieldset>
}

export function TaxonomyAdmin({ onAccessLost }: { onAccessLost: () => void }) {
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  const [games, setGames] = useState<Game[]>([])
  const [gameId, setGameId] = useState('')
  const [data, setData] = useState(emptyTaxonomy)
  const [name, setName] = useState('')
  const [kind, setKind] = useState('formats')
  const [formatId, setFormatId] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  useEffect(() => { let active = true; listGames().then(g => { if (active) setGames(g) }).catch(() => { if (active) setError('No se pudo cargar juegos.') }); return () => { active = false } }, [])
  useEffect(() => {
    let active = true; setData(emptyTaxonomy)
    if (gameId) taxonomyRequest<Taxonomy>(gameId).then(d => { if (active) setData(d) }).catch(() => { if (active) setError('No se pudo cargar el catálogo.') })
    return () => { active = false }
  }, [gameId])
  async function save(e: FormEvent) {
    e.preventDefault(); setBusy(true); setError('')
    try {
      await taxonomyRequest(gameId, `/${kind}`, { name, formatId: formatId || null })
      const updated = await taxonomyRequest<Taxonomy>(gameId)
      if (mounted.current) { setData(updated); setName('') }
    } catch (cause) { if (mounted.current) { if (cause instanceof AuthenticationError) onAccessLost(); else setError(cause instanceof Error ? cause.message : 'No se pudo guardar.') } }
    finally { if (mounted.current) setBusy(false) }
  }
  return <section aria-label="Administrar clasificación"><h2>Formatos y arquetipos</h2>
    <p>Catálogo por juego. Las clasificaciones presentadas se conservan históricamente.</p>
    {error && <ActionError message={error} />}
    <form onSubmit={e => void save(e)}><fieldset disabled={busy}>
      <label>Juego de la clasificación<select required value={gameId} onChange={e => { setGameId(e.target.value); setFormatId('') }}><option value="">Elegí un juego</option>{games.map(g => <option key={g.id} value={g.id}>{g.name}</option>)}</select></label>
      <label>Tipo de clasificación<select value={kind} onChange={e => setKind(e.target.value)}><option value="formats">Formato</option><option value="archetypes">Arquetipo</option></select></label>
      {kind === 'archetypes' && <label>Ámbito del arquetipo<select value={formatId} onChange={e => setFormatId(e.target.value)}><option value="">Todo el juego</option>{data.formats.map(f => <option key={f.id} value={f.id}>{f.name}</option>)}</select></label>}
      <label>Nombre de clasificación<input required value={name} onChange={e => setName(e.target.value)} /></label>
      <button disabled={!gameId}>Crear clasificación</button>
    </fieldset></form>
    <ul>{data.formats.map(f => <li key={f.id}>Formato: {f.name}</li>)}{data.archetypes.map(a => <li key={a.id}>Arquetipo: {a.name} · {data.formats.find(f => f.id === a.formatId)?.name ?? 'Todo el juego'}</li>)}</ul>
  </section>
}
