import { ActionError } from '../ActionError'
import { useEffect, useState, type FormEvent } from 'react'
import { identityRequest } from '../identity/api'

type Client = { id: string; name: string; origin: string; financeEnabled: boolean; thirdTimeEnabled: boolean; version: number;
  changes: { version: number; enabled: boolean; actorAccountId: string; at: string; module: string }[] }
type Context = { id: string; name: string; financeEnabled: boolean; thirdTimeEnabled: boolean; canManagePlatform: boolean }

export function ClientModules() {
  const [context, setContext] = useState<Context | null>(null)
  const [clients, setClients] = useState<Client[]>([])
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [name, setName] = useState('')
  const [origin, setOrigin] = useState('')
  const [connectionKey, setConnectionKey] = useState('')
  const [revision, setRevision] = useState(0)
  useEffect(() => {
    let active = true
    void identityRequest<Context>('/api/client').then(async value => {
      const rows = value.canManagePlatform ? await identityRequest<Client[]>('/api/platform/clients') : []
      if (active) { setContext(value); setClients(rows) }
    }).catch(cause => { if (active) { setContext(null); setClients([]); setError((cause as Error).message) } })
    return () => { active = false }
  }, [revision])
  async function change(action: () => Promise<unknown>) {
    setBusy(true); setError('')
    try { await action(); setRevision(v => v + 1) }
    catch (cause) { setClients([]); setError((cause as Error).message); setRevision(v => v + 1) }
    finally { setBusy(false) }
  }
  function create(event: FormEvent) {
    event.preventDefault()
    void change(() => identityRequest('/api/platform/clients', 'POST', { name, origin, connectionKey }))
  }
  return <section aria-label="Cliente y módulos">
    {error && <ActionError message={error} />}
    {context && <p>Cliente: {context.name}. Finanzas: {context.financeEnabled ? 'habilitadas' : 'solo lectura'}.</p>}
    {context && <p>Tercer tiempo: {context.thirdTimeEnabled ? 'habilitado' : 'solo lectura'}.</p>}
    {context?.canManagePlatform && <>
      <h2>Administración de clientes</h2>
      <p>Solo la empresa proveedora puede habilitar módulos. Cada cliente conserva sus propias cuentas y datos.</p>
      <form className="game-form" onSubmit={create}>
        <label>Nombre del cliente<input required maxLength={120} value={name} onChange={e => setName(e.target.value)} /></label>
        <label>Origen del cliente<input required type="url" value={origin} onChange={e => setOrigin(e.target.value)} placeholder="https://cliente.example.com" /></label>
        <label>Conexión preconfigurada<input required value={connectionKey} onChange={e => setConnectionKey(e.target.value)} placeholder="Client_empresa" /></label>
        <p>El operador debe preparar una base vacía y migrada. No ingreses contraseñas aquí.</p>
        <button disabled={busy}>Crear cliente</button>
      </form>
      {clients.map(client => <article className="game-card" key={client.id}>
        <h3>{client.name}</h3><p>{client.origin}</p>
        <p>Finanzas: {client.financeEnabled ? 'habilitadas' : 'solo lectura'}</p>
        <button disabled={busy} onClick={() => void change(() => identityRequest(`/api/platform/clients/${client.id}/finance`, 'PUT', {
          enabled: !client.financeEnabled, expectedVersion: client.version,
        }))}>{client.financeEnabled ? 'Deshabilitar escrituras de finanzas' : 'Habilitar finanzas'} para {client.name}</button>
        <p>Tercer tiempo: {client.thirdTimeEnabled ? 'habilitado' : 'solo lectura'}</p>
        <button disabled={busy} onClick={() => void change(() => identityRequest(`/api/platform/clients/${client.id}/third-time`, 'PUT', {
          enabled: !client.thirdTimeEnabled, expectedVersion: client.version,
        }))}>{client.thirdTimeEnabled ? 'Deshabilitar escrituras de tercer tiempo' : 'Habilitar tercer tiempo'} para {client.name}</button>
        <details><summary>Historial de habilitaciones</summary>
          <ul>{client.changes.map(change => <li key={change.version}>{change.module === 'ThirdTime' ? 'Tercer tiempo' : 'Finanzas'} · {change.enabled ? 'Habilitado' : 'Solo lectura'} · {new Date(change.at).toLocaleString()} · actor {change.actorAccountId}</li>)}</ul>
        </details>
      </article>)}
    </>}
  </section>
}
