import { PublicTournament } from './features/tournaments/PublicTournament'
import { TaxonomyAdmin } from './features/games/Taxonomy'
import { Metagame } from './features/games/Metagame'
import { useCallback, useEffect, useState } from 'react'
import { fetchHealth, pendingHealth, type HealthCheck } from './features/system/health'
import { GamesCatalog } from './features/games/GamesCatalog'
import { AccountPanel } from './features/identity/AccountPanel'
import { identityRequest, type PlayerProfile } from './features/identity/api'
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
  const invitedBeta = hostname === 'besttofriendo.com'
  const restricted = invitedBeta || hostname.endsWith('.pages.dev')
  if (!invitedBeta && restricted && hostname !== 'bestto-friendo.pages.dev')
    return <main className="main-content"><h1>Vista previa</h1><p>Esta versión no se conecta a la API de pruebas.</p></main>
  return !restricted && current.publicId !== null
    ? <PublicTournament key={current.publicId} id={current.publicId} />
    : <Workspace requested={current.page} restricted={restricted} invitedBeta={invitedBeta} />
}

function Workspace({ requested, restricted, invitedBeta }: { requested: string; restricted: boolean; invitedBeta: boolean }) {
  const [profile, setProfile] = useState<PlayerProfile | null>(null)
  const [sessionKey, setSessionKey] = useState(0)
  const [admin, setAdmin] = useState(false)
  const [expanded, setExpanded] = useState(false)
  const [accessNotice, setAccessNotice] = useState('')
  const expire = useCallback(() => {
    setAccessNotice('La sesión venció. Volvé a ingresar para continuar.')
    setProfile(null)
    setAdmin(false)
    setSessionKey(n => n + 1)
    window.location.hash = 'perfil'
  }, [])
  useEffect(() => {
    let active = true
    setAdmin(false)
    if (profile && !restricted) identityRequest<{ canManagePlatform: boolean }>('/api/client')
      .then(client => { if (active) setAdmin(client.canManagePlatform) })
      .catch(() => { if (active) setAdmin(false) })
    return () => { active = false }
  }, [profile, restricted])

  const links = restricted ? [
    ['inicio', 'Inicio', 'Accesos rápidos'],
    ...(profile?.canOrganizeTournaments ? [
      ['catalogo', 'Catálogo', 'Crear juegos y configurar formatos'],
      ['torneos', 'Mis torneos', 'Inscribir jugadores a mano y gestionar rondas'],
    ] : []),
    ...(invitedBeta && profile ? [
      ['inscripciones', 'Mis inscripciones', 'Inscribirme por enlace y presentar mi mazo'],
      ['mazos', 'Mis mazos', 'Crear y editar listas de cartas'],
    ] : []),
    ['perfil', 'Mi cuenta', 'Ingresar o recuperar el acceso'],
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
      {accessNotice && page === 'perfil' && <p role="alert">{profile ? 'Tus permisos cambiaron. Revisá los accesos disponibles en Inicio.' : accessNotice}</p>}
      {page === 'inicio' && <>
        <h1>{profile ? 'Hola, ' + profile.displayName : 'Bestto Friendo'}</h1>
        {restricted && <p className="lead">{profile ? 'Creá un juego en Catálogo. Después creá un torneo, configurá sus reglas y agregá jugadores en Inscripciones.' : invitedBeta ? 'Beta por invitación. Abrí Mi cuenta y pedí la verificación con tu correo invitado.' : 'Beta privada para el organizador. Ingresá desde Mi cuenta. Los jugadores se anotan en persona.'}</p>}
        {(profile || restricted) && <div className="shortcuts">{links.slice(1).map(([id, label, description]) =>
          <a key={id} href={'#' + id}><strong>{label} <span aria-hidden="true">↗</span></strong>{description}</a>)}</div>}
      </>}
      {restricted && page === 'estado' && <Services />}
      <div hidden={page !== 'perfil' && (restricted || page !== 'inicio' || !!profile)}>
        <AccountPanel privateBeta={restricted} key={sessionKey} onChange={setProfile}
          onLogin={() => {
            setAccessNotice('')
            if (requested === 'perfil' || !requested) window.location.hash = 'inicio'
          }} />
      </div>
      {!restricted && page === 'inicio' && <details className="diagnostics"><summary>Estado de los servicios</summary><Services /></details>}
      {page === 'administracion' && admin && profile && <ClientModules key={profile.id} />}
      {page === 'torneos' && profile?.canOrganizeTournaments && <TournamentDrafts manualOnly={restricted && !invitedBeta} hidePublication={restricted} key={profile.id} onAccessLost={expire} />}
      {page === 'mazos' && profile && <DeckLibrary key={profile.id} onSessionExpired={expire} />}
      {page === 'inscripciones' && profile && <Registrations key={profile.id} onSessionExpired={expire} />}
      {page === 'catalogo' && <>
        {profile?.canManageCatalog && <details><summary>Administrar formatos y arquetipos</summary><TaxonomyAdmin key={profile.id} onAccessLost={expire} /></details>}
        <GamesCatalog onAccessLost={expire} canCreate={profile?.canManageCatalog ?? false} />
      </>}
      {page === 'estadisticas' && <Metagame />}
    </main>
  </div>
}
