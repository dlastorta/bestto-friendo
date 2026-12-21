import { useEffect, useRef, useState } from 'react'
import { AuthenticationError } from '../identity/api'
import { tournamentRequest, TournamentPermissionError, type Tournament } from './api'

type Readiness = {
  rulesVersion: number; participationVersion: number; blocker: string | null; total: number
  missing: { playerId: string; displayName: string; isGuest: boolean }[]
}

export function TournamentStart({ tournament, onSaved, onAccessLost }: {
  tournament: Tournament; onSaved: (value: Tournament) => void; onAccessLost: () => void
}) {
  const [confirming, setConfirming] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const mounted = useRef(false)
  useEffect(() => { mounted.current = true; return () => { mounted.current = false } }, [])
  const [ready, setReady] = useState<Readiness | null>(null)
  const [retry, setRetry] = useState(0)
  const alert = useRef<HTMLParagraphElement>(null)
  useEffect(() => { if (error) alert.current?.focus() }, [error])
  useEffect(() => {
    if (tournament.status !== 'Draft') return
    let active = true
    setReady(null); setError(''); setConfirming(false)
    tournamentRequest<Readiness>(`/${tournament.id}/start/readiness`).then(data => {
      if (!active) return
      if (!Array.isArray(data?.missing) || data.rulesVersion !== tournament.rulesVersion ||
          data.participationVersion !== tournament.participationVersion) {
        setError('El torneo cambió. Usá «Recargar detalle del torneo» para ver el estado actual.')
      } else setReady(data)
    }).catch(cause => {
      if (!active) return
      if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) onAccessLost()
      else setError(cause.message)
    })
    return () => { active = false }
  }, [tournament.id, tournament.status, tournament.participationVersion, tournament.rulesVersion, retry, onAccessLost])
  async function start() {
    if (!ready || ready.blocker || busy) return
    setBusy(true); setError('')
    try {
      const result = await tournamentRequest<Tournament>(`/${tournament.id}/start`, {
        expectedRulesVersion: tournament.rulesVersion, expectedParticipationVersion: tournament.participationVersion,
      })
      if (mounted.current) onSaved(result)
    } catch (cause) {
      if (mounted.current) {
        if (cause instanceof AuthenticationError || cause instanceof TournamentPermissionError) onAccessLost()
        else {
          setReady(null); setConfirming(false)
          setError(cause instanceof Error ? cause.message : 'No se pudo iniciar el torneo.')
        }
      }
    } finally { if (mounted.current) setBusy(false) }
  }
  if (tournament.status !== 'Draft') return <p role="status">{tournament.status === 'Finished' ? 'Torneo finalizado.' : tournament.status === 'Correction' ? 'Torneo reabierto para correcciones.' : 'Torneo en curso.'} Reglas históricas y presentaciones bloqueadas. Inicio: {tournament.startedAt ? new Date(tournament.startedAt).toLocaleString() : 'registrado'}.</p>
  const registrations = '#torneos/' + tournament.id + '/inscripciones'
  const count = ready?.missing.length ?? 0
  return <section aria-label="Inicio del torneo" className="start-check">
    {error && <p ref={alert} tabIndex={-1} role="alert">{error}</p>}
    {!ready && !error && <p role="status">Comprobando requisitos de inicio…</p>}
    {ready?.blocker && <div id="start-blocker">
      <p>{ready.blocker}</p>
      {count > 0 && <>
        <strong>{count === 1 ? 'Falta 1 mazo' : `Faltan ${count} mazos`} de {ready.total}.</strong>
        <ul>{ready.missing.map(player => <li key={player.playerId}>
          {player.displayName} todavía no presentó su mazo.{' '}
          {player.isGuest && <a href={registrations + '/' + player.playerId}>Cargar mazo de {player.displayName}</a>}
        </li>)}</ul>
      </>}
      <a href={registrations}>Ir a Inscripciones</a>
    </div>}
    {(ready?.blocker || error) && <button onClick={() => setRetry(n => n + 1)}>Volver a comprobar</button>}
    {!confirming ? <button disabled={!ready || !!ready.blocker} aria-describedby={ready?.blocker ? 'start-blocker' : undefined}
      onClick={() => setConfirming(true)}>Comenzar torneo</button> : <>
      <p>Se requieren reglas configuradas, al menos dos jugadores y todos los mazos presentados. Al iniciar se guardan las reglas históricas y se bloquean inscripciones y cambios. No se puede volver a borrador.</p>
      <button disabled={busy} onClick={() => void start()}>Confirmar inicio</button>
      <button disabled={busy} onClick={() => setConfirming(false)}>Cancelar inicio</button>
    </>}
  </section>
}
