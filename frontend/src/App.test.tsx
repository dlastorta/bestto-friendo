import { afterEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import App from './App'

afterEach(() => {
  vi.unstubAllGlobals()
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
