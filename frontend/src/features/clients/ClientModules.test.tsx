import { afterEach, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { ClientModules } from './ClientModules'

afterEach(() => vi.unstubAllGlobals())
it('habilita tercer tiempo de manera independiente', async () => {
  const fetch = vi.fn(async (url: string) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (url === '/api/client') return response({ name: 'Plataforma', canManagePlatform: true })
    return response([{ id: 'client', name: 'Empresa', thirdTimeEnabled: false, financeEnabled: true, version: 4, changes: [] }])
  })
  vi.stubGlobal('fetch', fetch)
  render(<ClientModules />)
  fireEvent.click(await screen.findByRole('button', { name: 'Habilitar tercer tiempo para Empresa' }))
  await waitFor(() => expect(fetch).toHaveBeenCalledWith('/api/platform/clients/client/third-time', expect.objectContaining({
    method: 'PUT', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }), body: JSON.stringify({ enabled: true, expectedVersion: 4 }),
  })))
  expect(fetch.mock.calls.some(([url]) => url.endsWith('/finance'))).toBe(false)
})
const response = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body })
it('no consulta ni muestra administración para usuarios de clientes', async () => {
  const fetch = vi.fn(async () => response({ name: 'Empresa', financeEnabled: false, canManagePlatform: false }))
  vi.stubGlobal('fetch', fetch)
  render(<ClientModules />)
  await screen.findByText(/Cliente: Empresa/)
  expect(fetch).toHaveBeenCalledTimes(1)
  expect(screen.queryByRole('heading', { name: 'Administración de clientes' })).not.toBeInTheDocument()
})

it('permite al operador habilitar con CSRF y versión y retira el panel al revocarse', async () => {
  let allowed = true
  const fetch = vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (url === '/api/client') return response({ name: 'Plataforma', financeEnabled: false, canManagePlatform: allowed })
    if (options?.method === 'PUT') { allowed = false; return response({}) }
    return response([{ id: 'client', name: 'Empresa', origin: 'https://client.example.test', financeEnabled: false, version: 3, changes: [] }])
  })
  vi.stubGlobal('fetch', fetch)
  render(<ClientModules />)
  fireEvent.click(await screen.findByRole('button', { name: 'Habilitar finanzas para Empresa' }))
  await waitFor(() => expect(fetch).toHaveBeenCalledWith('/api/platform/clients/client/finance', expect.objectContaining({
    method: 'PUT', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }), body: JSON.stringify({ enabled: true, expectedVersion: 3 }),
  })))
  await waitFor(() => expect(screen.queryByRole('heading', { name: 'Administración de clientes' })).not.toBeInTheDocument())
})
