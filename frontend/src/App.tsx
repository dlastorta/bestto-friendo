import { PublicTournament } from './features/tournaments/PublicTournament'
import { TaxonomyAdmin } from './features/games/Taxonomy'
import { Metagame } from './features/games/Metagame'
import { useCallback, useEffect, useState } from 'react'
import { fetchHealth, pendingHealth, type HealthCheck } from './features/system/health'
import { GamesCatalog } from './features/games/GamesCatalog'
import { AccountPanel } from './features/identity/AccountPanel'
import { currentProfile, identityRequest, type PlayerProfile } from './features/identity/api'
import { DeckLibrary } from './features/decks/DeckLibrary'
import { TournamentDrafts } from './features/tournaments/TournamentDrafts'
import { Registrations } from './features/tournaments/Registrations'
import { ClientModules } from './features/clients/ClientModules'

type ServiceCardProps = {
  label: string
  description: string
  check: HealthCheck
  code: string
}

function ServiceCard({ label, description, check, code }: ServiceCardProps) {
  const status = check.state === 'ok'
    ? 'Conectado'
    : check.state === 'pending'
      ? 'Comprobando'
      : 'Sin conexión'

  return (
    <article className="service-card">
      <div className="service-card-top">
        <div className="service-icon" aria-hidden="true">{code}</div>
        <span className={`status status--${check.state}`} role="status">
          <span className="status-dot" />{status}
        </span>
      </div>
      <h3>{label}</h3>
      <p>{description}</p>
      <div className="service-detail">{check.detail}</div>
    </article>
  )
}

function Services() {
  const [api, setApi] = useState<HealthCheck>(pendingHealth)
  const [database, setDatabase] = useState<HealthCheck>(pendingHealth)
  const [refreshing, setRefreshing] = useState(false)

  const refresh = useCallback(async () => {
    setRefreshing(true)
    const [apiHealth, dbHealth] = await Promise.all([
      fetchHealth('/api/health/live'),
      fetchHealth('/api/health/ready'),
    ])
    setApi(apiHealth)
    setDatabase(dbHealth)
    setRefreshing(false)
  }, [])

  useEffect(() => {
    void refresh()
  }, [refresh])

  return <>
        <div className="section-heading">
          <div>
            <h2>Estado de los servicios</h2>
            <p>Estado actual de la API y su conexión con la base de datos.</p>
          </div>
          <button type="button" onClick={() => void refresh()} disabled={refreshing}>
            <span aria-hidden="true">↻</span> {refreshing ? 'Actualizando…' : 'Actualizar'}
          </button>
        </div>

        <div className="service-grid">
          <ServiceCard
            label="ASP.NET Core API"
            description="Servicio HTTP y endpoints de sistema."
            check={api}
            code="API"
          />
          <ServiceCard
            label="PostgreSQL"
            description="Disponibilidad de la base de datos."
            check={database}
            code="DB"
          />
        </div>

  </>
}

function route() {
  const hash = window.location.hash.slice(1)
  const params = new URLSearchParams(hash)
  const page = hash.startsWith('account-') ? 'perfil' : params.has('inscripcion') ? 'inscripciones' : hash.split('/')[0]
  return { page, publicId: params.get('torneo') }
}

function SessionStatus() {
  const [message, setMessage] = useState('Consultando sesión…')
  useEffect(() => {
    let active = true
    void currentProfile().then(profile => {
      if (active) setMessage(profile ? 'Sesión iniciada como ' + profile.displayName : 'No hay una sesión iniciada.')
    }).catch(() => { if (active) setMessage('No se pudo consultar el estado de tu sesión.') })
    return () => { active = false }
  }, [])
  return <section><h1>Mi cuenta</h1><p role="status">{message}</p>
    <p className="lead">El registro y la recuperación de cuentas están cerrados hasta habilitar el correo de verificación.</p>
  </section>
}

export default function App({ hostname = location.hostname }: { hostname?: string }) {
  const [current, setCurrent] = useState(route)
  useEffect(() => {
    function navigate(event: HashChangeEvent) {
      // La pantalla de seguridad elimina el token de la URL en cuanto lo recibe.
      setCurrent(new URL(event.newURL || location.href).hash.startsWith('#account-')
        ? { page: 'perfil', publicId: null } : route())
    }
    window.addEventListener('hashchange', navigate)
    return () => window.removeEventListener('hashchange', navigate)
  }, [])
  const restricted = hostname.endsWith('.pages.dev')
  if (restricted && hostname !== 'bestto-friendo.pages.dev')
    return <main className="main-content"><h1>Vista previa</h1><p>Esta versión no se conecta a la API de pruebas.</p></main>
  return !restricted && current.publicId !== null
    ? <PublicTournament key={current.publicId} id={current.publicId} />
    : <Workspace requested={current.page} restricted={restricted} />
}

function Workspace({ requested, restricted }: { requested: string; restricted: boolean }) {
  const [profile, setProfile] = useState<PlayerProfile | null>(null)
  const [sessionKey, setSessionKey] = useState(0)
  const [admin, setAdmin] = useState(false)
  const [expanded, setExpanded] = useState(false)
  const expire = useCallback(() => {
    setProfile(null)
    setAdmin(false)
    setSessionKey(n => n + 1)
    window.location.hash = 'perfil'
  }, [])
  useEffect(() => {
    let active = true
    setAdmin(false)
    if (profile) identityRequest<{ canManagePlatform: boolean }>('/api/client')
      .then(client => { if (active) setAdmin(client.canManagePlatform) })
      .catch(() => { if (active) setAdmin(false) })
    return () => { active = false }
  }, [profile])

  const links = restricted ? [
    ['inicio', 'Inicio', 'Accesos rápidos'],
    ['perfil', 'Mi cuenta', 'Consultar el estado de tu sesión'],
    ['estado', 'Estado de los servicios', 'Comprobar la API y la base de datos'],
  ] : [
    ['inicio', 'Inicio', 'Accesos rápidos'],
    ...(profile?.canOrganizeTournaments ? [['torneos', 'Mis torneos', 'Crear un torneo o gestionar rondas y resultados']] : []),
    ...(profile ? [
      ['inscripciones', 'Mis inscripciones', 'Consultar torneos y presentar un mazo'],
      ['mazos', 'Mis mazos', 'Crear y editar listas de cartas'],
    ] : []),
    ['catalogo', 'Catálogo', 'Explorar juegos y facciones'],
    ['estadisticas', 'Estadísticas', 'Consultar el metajuego por formato'],
    ...(admin ? [['administracion', 'Administración', 'Gestionar clientes y módulos']] : []),
    ['perfil', profile ? 'Mi perfil' : 'Ingresar', 'Cuenta y seguridad'],
  ]
  const [page, title] = links.find(([id]) => id === requested)
    ?? links.find(([id]) => id === (requested && !profile && !restricted ? 'perfil' : 'inicio'))!
  useEffect(() => {
    document.title = title + ' · Bestto Friendo'
    setExpanded(false)
    document.getElementById('contenido')?.focus()
  }, [page, title])

  return <div className="app-shell workspace">
    <aside className="sidebar">
      <a className="brand-link" href="#inicio"><span className="logo-mark">B</span>Bestto Friendo</a>
      <button className="menu-toggle" aria-controls="navigation" aria-expanded={expanded}
        onClick={() => setExpanded(!expanded)}>Menú</button>
      <nav id="navigation" aria-label="Principal" className={expanded ? 'expanded' : ''}>
        {links.map(([id, label]) => <a key={id} href={'#' + id} aria-current={page === id ? 'page' : undefined}
          onClick={() => setExpanded(false)}>{label}</a>)}
      </nav>
    </aside>
    <main id="contenido" tabIndex={-1}>
      <div className="page-name">{title}</div>
      {page === 'inicio' && <>
        <h1>{profile ? 'Hola, ' + profile.displayName : 'Bestto Friendo'}</h1>
        {restricted && <p className="lead">Prueba privada. Los torneos, el catálogo y las inscripciones todavía no están habilitados en este sitio.</p>}
        {(profile || restricted) && <div className="shortcuts">{links.slice(1).map(([id, label, description]) =>
          <a key={id} href={'#' + id}><strong>{label} <span aria-hidden="true">↗</span></strong>{description}</a>)}</div>}
      </>}
      {restricted && page === 'perfil' && <SessionStatus />}
      {restricted && page === 'estado' && <Services />}
      {!restricted && <div hidden={page !== 'perfil' && !(page === 'inicio' && !profile)}>
        <AccountPanel key={sessionKey} onChange={setProfile} />
      </div>}
      {!restricted && page === 'inicio' && <details className="diagnostics"><summary>Estado de los servicios</summary><Services /></details>}
      {page === 'administracion' && admin && profile && <ClientModules key={profile.id} />}
      {page === 'torneos' && profile?.canOrganizeTournaments && <TournamentDrafts key={profile.id} onAccessLost={expire} />}
      {page === 'mazos' && profile && <DeckLibrary key={profile.id} onSessionExpired={expire} />}
      {page === 'inscripciones' && profile && <Registrations key={profile.id} onSessionExpired={expire} />}
      {page === 'catalogo' && <>
        {profile?.canManageCatalog && <details><summary>Administrar formatos y arquetipos</summary><TaxonomyAdmin key={profile.id} onAccessLost={expire} /></details>}
        <GamesCatalog canCreate={profile?.canManageCatalog ?? false} />
      </>}
      {page === 'estadisticas' && <Metagame />}
    </main>
  </div>
}
