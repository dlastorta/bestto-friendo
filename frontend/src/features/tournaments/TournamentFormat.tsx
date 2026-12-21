import { ActionError } from '../ActionError'
import { useEffect, useRef, useState } from 'react'
import { AuthenticationError } from '../identity/api'
import { tournamentRequest, TournamentPermissionError, type Tournament } from './api'

export type Format = { estimatedPlayers: number; swissRounds: number; topEight: boolean }

export function FormatFields({ initial, onAccessLost }: { initial?: Format | null; onAccessLost: () => void }) {
  const [players, setPlayers] = useState(initial?.estimatedPlayers.toString() ?? '')
  const [plan, setPlan] = useState(initial)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  const invalid = !!players && (!Number.isInteger(Number(players)) || Number(players) < 2)
  useEffect(() => {
    if (!players || invalid || plan?.estimatedPlayers === Number(players)) return
    let active = true
    const timer = setTimeout(() => {
      tournamentRequest<Format>('/format-suggestion?players=' + encodeURIComponent(players)).then(value => {
        if (active) setPlan(value)
      }).catch(cause => {
        if (!active) return
        if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) onAccessLost()
        else setError(cause.message)
      })
    }, 250)
    return () => { active = false; clearTimeout(timer) }
  }, [players, invalid, plan?.estimatedPlayers, onAccessLost, retry])
  return <fieldset className="format-fields">
    <legend>Formato del torneo</legend>
    <label>Jugadores estimados<input type="number" min="2" step="1" name="players" required value={players} aria-invalid={invalid}
      onChange={e => { setPlayers(e.target.value); setPlan(null); setError('') }} /></label>
    {invalid && <small role="alert">Ingresá un número entero de al menos 2 jugadores.</small>}
    <small>Sugerimos 3 rondas hasta 8 jugadores, 4 hasta 16, 5 hasta 32 y una más al duplicar el cupo. Desde 17 sugerimos Top 8. Podés ajustar el formato hasta iniciar.</small>
    {error && <><ActionError message={error} /><button type="button" onClick={() => { setRetry(n => n + 1); setError('') }}>Reintentar</button></>}
    {!plan && players && !invalid && !error && <p role="status">Calculando sugerencia…</p>}
    <label>Rondas suizas<input key={plan?.estimatedPlayers} name="rounds" type="number" required min="1"
      disabled={!plan} defaultValue={plan?.swissRounds ?? ''} /></label>
    <label><input key={plan?.estimatedPlayers} name="top" type="checkbox" disabled={!plan} defaultChecked={plan?.topEight} /> Jugar Top 8</label>
  </fieldset>
}

export function readFormat(form: HTMLFormElement): Format | null {
  const data = new FormData(form)
  if (!data.get('rounds')) return null
  return { estimatedPlayers: Number(data.get('players')), swissRounds: Number(data.get('rounds')), topEight: data.has('top') }
}

export function FormatEditor({ tournament, onSaved, onAccessLost }: {
  tournament: Tournament; onSaved: (t: Tournament) => void; onAccessLost: () => void
}) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const alert = useRef<HTMLParagraphElement>(null)
  useEffect(() => { if (error) alert.current?.focus() }, [error])
  const format = tournament.format
  const summary = format ? `${format.swissRounds} rondas suizas · ${format.topEight ? 'con Top 8' : 'sin Top 8'}` : 'Avance manual'
  if (tournament.status !== 'Draft') return <p>{summary}</p>
  return <details><summary>Editar formato · {summary}</summary>
    <form className="game-form" onSubmit={async event => {
      event.preventDefault()
      const form = event.currentTarget
      const format = readFormat(form)
      if (!format) { setError('Esperá la sugerencia y completá las rondas.'); return }
      setBusy(true); setError('')
      try {
        const updated = await tournamentRequest<Tournament>('/' + tournament.id + '/format',
          { format, expectedRulesVersion: tournament.rulesVersion }, 'PUT')
        if (form.isConnected) onSaved(updated)
      } catch (cause) {
        if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) onAccessLost()
        else setError(cause instanceof Error ? cause.message : 'No se pudo guardar. Reintentá.')
      } finally { setBusy(false) }
    }}>
      <FormatFields initial={format} onAccessLost={onAccessLost} />
      {error && <p ref={alert} tabIndex={-1} role="alert">{error}</p>}
      <button disabled={busy}>Guardar formato</button>
    </form>
  </details>
}
