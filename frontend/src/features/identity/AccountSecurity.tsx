import { ActionError } from '../ActionError'
import { useEffect, useState } from 'react'
import { csrfHeaders, identityRequest } from './api'

// Keep tokens only in component memory; remove the fragment before any requests or navigation.
function readLink() {
  const hash = window.location.hash
  if (!hash.startsWith('#account-')) return null
  const [action, query] = hash.slice(9).split('?')
  const values = new URLSearchParams(query)
  return { action, email: values.get('email') ?? '', token: values.get('token') ?? '' }
}

export function AccountSecurity({ signedIn, onSessionEnded, privateBeta = false }: { privateBeta?: boolean; signedIn: boolean; onSessionEnded: () => void }) {
  const [link, setLink] = useState(readLink)
  useEffect(() => { if (link) window.history.replaceState(null, '', window.location.pathname + window.location.search) }, [link])
  const [email, setEmail] = useState(link?.email ?? '')
  const [password, setPassword] = useState('')
  const [google, setGoogle] = useState(false)
  const [message, setMessage] = useState(link?.action === 'google-error' ? 'No se pudo ingresar con Google. Si ya tenés cuenta con ese email, iniciá sesión y vinculá Google desde tu perfil.' : link?.action === 'google-success' ? 'Google conectado correctamente.' : '')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [used, setUsed] = useState(false)
  const [methods, setMethods] = useState<{ hasPassword: boolean; hasGoogle: boolean } | null>(null)
  useEffect(() => {
    function receiveLink() {
      const incoming = readLink()
      if (!incoming) return
      window.history.replaceState(null, '', window.location.pathname + window.location.search)
      setLink(incoming); setEmail(incoming.email); setPassword(''); setUsed(false); setError(''); setMessage('')
    }
    window.addEventListener('hashchange', receiveLink)
    return () => window.removeEventListener('hashchange', receiveLink)
  }, [])
  useEffect(() => {
    if (privateBeta) return
    let active = true
    void identityRequest<{ google: boolean }>('/api/auth/providers').then(v => { if (active) setGoogle(v.google) }).catch(() => {})
    if (signedIn) void identityRequest<{ hasPassword: boolean; hasGoogle: boolean }>('/api/auth/methods').then(v => { if (active) setMethods(v) }).catch(() => {})
    else setMethods(null)
    return () => { active = false }
  }, [signedIn, privateBeta])
  async function run(action: () => Promise<void>) {
    setBusy(true); setError(''); setMessage('')
    try { await action() } catch (cause) { setError(cause instanceof Error ? cause.message : 'No se pudo completar la operación.') }
    finally { setBusy(false) }
  }
  async function googleStart() {
    const headers = await csrfHeaders()
    const form = document.createElement('form')
    form.method = 'POST'; form.action = `/api/auth/google/start${signedIn ? '?link=true' : ''}`
    const token = document.createElement('input')
    token.type = 'hidden'; token.name = '__RequestVerificationToken'; token.value = headers['X-CSRF-TOKEN']
    form.append(token); document.body.append(form); form.submit(); form.remove()
  }
  return <section className="account-security" aria-label="Seguridad de la cuenta">
    <h3>Acceso y recuperación</h3>
    {privateBeta && !signedIn && !link && <p>Primer ingreso: ingresá el email invitado y pedí la verificación. Una vez confirmado, usá Recuperar contraseña para elegir tu clave.</p>}
    {error && <ActionError message={error} />}{message && <p role="status">{message}</p>}
    <fieldset disabled={busy}>
      {!used && link?.action === 'confirm' && <button onClick={() => void run(async () => {
        await identityRequest('/api/auth/confirm-email', 'POST', { email: link.email, token: link.token })
        setUsed(true); setMessage(privateBeta ? 'Email verificado. Usá Recuperar contraseña para elegir tu primera contraseña.' : 'Email verificado. Ya podés iniciar sesión.')
      })}>Confirmar mi email</button>}
      {!used && link?.action === 'reset' && <form className="game-form" onSubmit={e => { e.preventDefault(); void run(async () => {
        await identityRequest('/api/auth/reset-password', 'POST', { email: link.email, token: link.token, password })
        setPassword(''); setUsed(true); onSessionEnded(); setMessage('Contraseña actualizada. Iniciá sesión nuevamente.')
      }) }}>
        <label>Nueva contraseña<input type="password" autoComplete="new-password" minLength={12} maxLength={128} required value={password} onChange={e => setPassword(e.target.value)} /></label>
        <button>Guardar nueva contraseña</button>
      </form>}
      <form className="game-form" onSubmit={e => { e.preventDefault(); void run(async () => {
        await identityRequest('/api/auth/recovery', 'POST', { email })
        setMessage('Si existe una cuenta verificada, recibirá un enlace para establecer una contraseña.')
      }) }}>
        <label>Email para recuperar o verificar<input type="email" required maxLength={254} value={email} onChange={e => setEmail(e.target.value)} /></label>
        <button>Recuperar contraseña</button>
        <button type="button" disabled={!email} onClick={() => void run(async () => {
          await identityRequest('/api/auth/confirmation', 'POST', { email })
          setMessage(privateBeta ? 'Si el correo está invitado y pendiente de verificación, vas a recibir un enlace. Si ya lo verificaste, usá Recuperar contraseña.' : 'Si la cuenta necesita verificación, recibirá un enlace por email.')
        })}>{privateBeta ? 'Solicitar verificación' : 'Reenviar verificación'}</button>
      </form>
      {google && !methods?.hasGoogle && <button onClick={() => void run(googleStart)}>{signedIn ? 'Vincular Google a mi cuenta' : 'Continuar con Google'}</button>}
      {signedIn && methods?.hasGoogle && <>
        <p>Google vinculado.{!methods.hasPassword && ' Para desvincularlo, primero establecé una contraseña usando recuperación por email.'}</p>
        <button disabled={!methods.hasPassword} onClick={() => void run(async () => {
          await identityRequest('/api/auth/google/unlink', 'POST', {})
          onSessionEnded(); setMessage('Google desvinculado. Iniciá sesión con tu contraseña.')
        })}>Desvincular Google y cerrar sesiones</button>
      </>}
    </fieldset>
  </section>
}
