import { afterEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import App from './App'

afterEach(() => {
  vi.unstubAllGlobals()
  history.replaceState(null, '', '/')
})

it('Pages mantiene la navegación de la prueba privada sin solicitar datos de negocio', async () => {
  history.replaceState(null, '', '/#catalogo')
  const request = vi.fn(async (url: string) => ({
    ok: url !== '/api/me', status: url === '/api/me' ? 401 : 200,
    json: async () => ({ status: url.endsWith('/ready') ? 'ready' : 'healthy' }),
  }))
  vi.stubGlobal('fetch', request)
  render(<App hostname="bestto-friendo.pages.dev" />)
  expect(screen.getByRole('navigation')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Catálogo' })).toBeNull()
  fireEvent.click(screen.getByRole('link', { name: 'Mi cuenta' }))
  expect(await screen.findByRole('button', { name: 'Iniciar sesión' })).toBeInTheDocument()
  expect(screen.queryByText('Registrarme')).toBeNull()
  fireEvent.click(screen.getByRole('link', { name: 'Estado de los servicios' }))
  expect(await screen.findByText('Base de datos conectada')).toBeInTheDocument()
  expect(request.mock.calls.map(([url]) => url)).toEqual(['/api/me', '/api/health/live', '/api/health/ready'])
})

it.each(['perfil', 'account-reset'])('vuelve a Inicio al iniciar sesión desde #%s en la beta', async page => {
  history.replaceState(null, '', '/#' + page)
  let loggedIn = false
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    if (url === '/api/auth/login') loggedIn = true
    const anonymous = url === '/api/me' && !loggedIn
    return {
      ok: !anonymous, status: anonymous ? 401 : 200,
      json: async () => url === '/api/auth/csrf' ? { token: 'csrf-test' }
        : { id: '1', displayName: 'Ana', canOrganizeTournaments: true },
    }
  }))
  render(<App hostname="bestto-friendo.pages.dev" />)
  const login = await screen.findByRole('button', { name: 'Iniciar sesión' })
  fireEvent.change(screen.getByLabelText('Email'), { target: { value: 'ana@example.org' } })
  fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'test-password' } })
  fireEvent.click(login)
  expect(await screen.findByRole('heading', { name: 'Hola, Ana' })).toBeInTheDocument()
  expect(location.hash).toBe('#inicio')
})

it('una vista previa de Pages no consulta la API ni por un enlace de torneo', () => {
  history.replaceState(null, '', '/#torneo=example')
  const request = vi.fn()
  vi.stubGlobal('fetch', request)
  render(<App hostname="preview.bestto-friendo.pages.dev" />)
  expect(screen.getByText('Vista previa')).toBeInTheDocument()
  expect(request).not.toHaveBeenCalled()
})

describe('Slice 00 · pantalla de estado', () => {
  it('muestra API y PostgreSQL al consultar ambos health checks', async () => {
    const fetchMock = vi.fn(async (input: string) => ({
      ok: input !== '/api/me',
      status: input === '/api/me' ? 401 : 200,
      json: async () => input === '/api/games' ? [] : ({ status: input.includes('/ready') ? 'ready' : 'healthy' }),
    }))
    vi.stubGlobal('fetch', fetchMock)

    render(<App />)

    expect(screen.getByText('ASP.NET Core API')).toBeInTheDocument()
    expect(screen.getByText('PostgreSQL')).toBeInTheDocument()
    await waitFor(() => {
      expect(screen.getByText('Base de datos conectada')).toBeInTheDocument()
      expect(screen.getByText('Servicio operativo')).toBeInTheDocument()
    })
    expect(fetchMock).toHaveBeenCalledWith('/api/health/live', expect.anything())
    expect(fetchMock).toHaveBeenCalledWith('/api/health/ready', expect.anything())
  })

  it('distingue readiness caída de liveness operativa', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: string) => ({
      ok: input !== '/api/me' && !input.includes('/ready'),
      status: input === '/api/me' ? 401 : input.includes('/ready') ? 503 : 200,
      json: async () => input === '/api/games' ? [] : ({ status: 'healthy' }),
    })))

    render(<App />)

    await waitFor(() => {
      expect(screen.getByText('Servicio operativo')).toBeInTheDocument()
      expect(screen.getByText('Servicio no disponible')).toBeInTheDocument()
    })
  })
})

it('abre el catálogo por enlace y filtra sin cargar torneos privados', async () => {
  history.replaceState(null, '', '/#catalogo')
  const request = vi.fn(async (url: string) => ({
    ok: url !== '/api/me', status: url === '/api/me' ? 401 : 200,
    json: async () => url === '/api/games' ? [{ id: '1', name: 'Cobalto', factions: [] }] : {},
  }))
  vi.stubGlobal('fetch', request)
  render(<App />)
  expect(await screen.findByText('Cobalto')).toBeInTheDocument()
  fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'otro' } })
  expect(screen.queryByText('Cobalto')).toBeNull()
  expect(request.mock.calls.some(([url]) => url.startsWith('/api/tournaments'))).toBe(false)
  history.replaceState(null, '', '/')
})

it('el dominio propio ofrece verificación por invitación sin registro general', async () => {
  history.replaceState(null, '', '/#perfil')
  vi.stubGlobal('fetch', vi.fn(async () => ({ ok: false, status: 401 })))
  render(<App hostname="besttofriendo.com" />)
  expect(await screen.findByText('Solicitar verificación')).toBeInTheDocument()
  expect(screen.queryByText('Registrarme')).toBeNull()
  expect(screen.queryByText('Continuar con Google')).toBeNull()
})
