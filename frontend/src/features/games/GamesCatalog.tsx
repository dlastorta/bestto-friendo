import { ActionError } from '../ActionError'
import { useEffect, useState, type FormEvent } from 'react'
import { GameApiError, createGame, editGame, listGames, type Game } from './api'

function GameEditor({ game, onSaved, onAccessLost }: { onAccessLost?: () => void; game: Game; onSaved: (updated: Game) => void }) {
  const [editing, setEditing] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [saved, setSaved] = useState(false)
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)
    const existing = game.factions.map(f => ({
      id: f.id, name: String(data.get(f.id)).trim(), disabled: !data.has('active-' + f.id),
    }))
    const additions = String(data.get('new')).split(/[\r\n,]+/).map(s => s.trim()).filter(Boolean)
      .map(name => ({ id: null, name, disabled: false }))
    setBusy(true)
    setError('')
    try {
      onSaved(await editGame(game, [...existing, ...additions], Number(data.get('min')), Number(data.get('max'))))
      setEditing(false)
      setSaved(true)
    } catch (cause) {
      if (cause instanceof GameApiError && [401, 403].includes(cause.status)) onAccessLost?.()
      setError(cause instanceof Error ? cause.message : 'No se pudo guardar el juego.')
    } finally { setBusy(false) }
  }
  if (!editing) return <>
    <button className="edit-game" onClick={() => { setEditing(true); setError(''); setSaved(false) }}>Editar juego</button>
    {saved && <p role="status">Cambios guardados en {game.name}.</p>}
  </>
  return <form className="game-form faction-editor" onSubmit={submit}>
    <h3>Editar {game.name}</h3>
    <label>Agregar facciones<textarea name="new" rows={2} placeholder="Una por línea o separadas por comas" /></label>
    <p>Desmarcá Activa para quitar una facción de las nuevas selecciones. Se conserva el historial.</p>
    {game.factions.map(f => <div key={f.id}>
      <input name={f.id} aria-label={'Nombre de ' + f.name} defaultValue={f.name} required maxLength={80} />
      <label><input type="checkbox" name={'active-' + f.id} aria-label={f.name + ' activa'} defaultChecked={!f.disabled} /> Activa</label>
    </div>)}
    <div>
      <label>Mínimo<input name="min" type="number" min={1} max={50} required defaultValue={game.minimumFactions} /></label>
      <label>Máximo<input name="max" type="number" min={1} max={50} required defaultValue={game.maximumFactions} /></label>
    </div>
    {error && <ActionError message={error} />}
    <div>
      <button disabled={busy}>Guardar cambios</button>
      <button type="button" disabled={busy} onClick={() => setEditing(false)}>Cancelar</button>
    </div>
  </form>
}

export function GamesCatalog({ canCreate = false, onAccessLost }: { canCreate?: boolean; onAccessLost?: () => void }) {
  const [query, setQuery] = useState('')
  const [games, setGames] = useState<Game[]>([])
  const [loading, setLoading] = useState(true)
  const [loadingError, setLoadingError] = useState<string | null>(null)
  const [name, setName] = useState('')
  const [factionsText, setFactionsText] = useState('')
  const [minimumFactions, setMinimumFactions] = useState(1)
  const [maximumFactions, setMaximumFactions] = useState(1)
  const [saving, setSaving] = useState(false)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)

  const fetchCatalog = async () => {
    setLoading(true)
    setLoadingError(null)
    try {
      setGames(await listGames())
    } catch (error) {
      setLoadingError(error instanceof Error ? error.message : 'No se pudo cargar el catálogo.')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void fetchCatalog()
  }, [])

  const submitGame = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setSaveError(null)
    setMessage(null)
    const factions = factionsText.split(/[\r\n,]+/).map(value => value.trim()).filter(Boolean)

    if (factions.length === 0) {
      setSaveError('Agregá al menos una facción o color.')
      return
    }

    setSaving(true)
    try {
      const game = await createGame({ name: name.trim(), factions, minimumFactions, maximumFactions })
      setGames(previous => [...previous, game].sort((left, right) => left.name.localeCompare(right.name)))
      setName('')
      setFactionsText('')
      setMinimumFactions(1)
      setMaximumFactions(1)
      setMessage(`El juego «${game.name}» se creó correctamente.`)
    } catch (error) {
      if (error instanceof GameApiError && [401, 403].includes(error.status)) onAccessLost?.()
      setSaveError(error instanceof Error ? error.message : 'No se pudo crear el juego.')
    } finally {
      setSaving(false)
    }
  }

  const matches = games.filter(game => game.name.toLocaleLowerCase().includes(query.trim().toLocaleLowerCase()))
  return (
    <section className="games-section" aria-labelledby="games-heading">
      <div className="section-heading">
        <div>
          <h2 id="games-heading">Juegos y facciones</h2>
          <p>Definí el universo de cada juego antes de crear torneos o mazos.</p>
        </div>
        <span className="catalog-count">{games.length} {games.length === 1 ? 'juego' : 'juegos'}</span>
      </div>

      <div className="catalog-layout">
        {canCreate ? <form className="game-form" onSubmit={(event) => void submitGame(event)}>
          <div className="form-header">
            <span className="form-icon" aria-hidden="true">+</span>
            <div>
              <h3>Nuevo juego</h3>
              <p>Creá un juego con sus facciones y reglas de selección.</p>
            </div>
          </div>

          <label htmlFor="game-name">Nombre del juego</label>
          <input
            id="game-name"
            required
            maxLength={120}
            minLength={2}
            value={name}
            onChange={event => setName(event.target.value)}
            placeholder="Ej. Legend of the Five Rings"
          />

          <label htmlFor="game-factions">Facciones o colores</label>
          <textarea
            id="game-factions"
            required
            value={factionsText}
            onChange={event => setFactionsText(event.target.value)}
            placeholder={'León\nGrulla\nDragón\nEscorpión'}
            rows={5}
            aria-describedby="factions-help"
          />
          <p className="input-help" id="factions-help">Una por línea, o separadas por coma. Máximo 50.</p>

          <div className="form-columns">
            <div>
              <label htmlFor="minimum-factions">Selección mínima</label>
              <input
                id="minimum-factions"
                type="number"
                required
                min={1}
                max={50}
                value={minimumFactions}
                onChange={event => setMinimumFactions(Number(event.target.value))}
              />
            </div>
            <div>
              <label htmlFor="maximum-factions">Selección máxima</label>
              <input
                id="maximum-factions"
                type="number"
                required
                min={1}
                max={50}
                value={maximumFactions}
                onChange={event => setMaximumFactions(Number(event.target.value))}
              />
            </div>
          </div>
          <p className="input-help">Ej.: L5R puede usar 1; Magic puede permitir hasta 5 colores.</p>
          {saveError && <ActionError message={saveError} />}
          {message && <div role="status" className="form-alert form-alert--success">{message}</div>}
          <button type="submit" className="primary-button" disabled={saving}>
            {saving ? 'Guardando…' : 'Crear juego'}
          </button>
        </form> : <p className="catalog-empty">La creación de juegos está reservada a administradores del catálogo.</p>}

        <div className="catalog-list" aria-live="polite">
          {loading && <div className="catalog-empty">Cargando juegos…</div>}
          {loadingError && (
            <div className="catalog-empty" role="alert">
              <p>{loadingError}</p>
              <button type="button" onClick={() => void fetchCatalog()}>Reintentar</button>
            </div>
          )}
          {!loading && !loadingError && games.length === 0 && (
            <div className="catalog-empty">
              <span className="empty-symbol" aria-hidden="true">◇</span>
              <h3>Todavía no hay juegos</h3>
              <p>Creá el primero para comenzar a configurar facciones.</p>
            </div>
          )}
          <input type="search" aria-label="Buscar juego por nombre" placeholder="Buscar juego por nombre" value={query} onChange={event => setQuery(event.target.value)} />
          {!loading && !loadingError && games.length > 0 && !matches.length && <p>No hay juegos con ese nombre.</p>}
          {!loading && !loadingError && matches.map(game => (
            <article key={game.id} className="game-card">
              <div className="game-card-heading">
                <div className="game-monogram" aria-hidden="true">{game.name[0].toUpperCase()}</div>
                <div>
                  <h3>{game.name}</h3>
                  <p>{game.factions.length} {game.factions.length === 1 ? 'facción definida' : 'facciones definidas'}</p>
                </div>
              </div>
              <div className="faction-tags">
                {game.factions.map(faction => <span key={faction.id} className="faction-tag">{faction.name}{faction.disabled && ' (inactiva)'}</span>)}
              </div>
              <p className="selection-rule">Selección permitida: <strong>
                {game.minimumFactions === game.maximumFactions
                  ? `${game.minimumFactions} ${game.minimumFactions === 1 ? 'facción' : 'facciones'}`
                  : `${game.minimumFactions} a ${game.maximumFactions} facciones`}
              </strong></p>
              {canCreate && <GameEditor game={game} onAccessLost={onAccessLost} onSaved={updated =>
                setGames(previous => previous.map(item => item.id === updated.id ? updated : item))} />}
            </article>
          ))}
        </div>
      </div>
    </section>
  )
}
