import { afterEach, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { ThirdTime } from './ThirdTime'

afterEach(() => vi.unstubAllGlobals())
const event = { id: 'event', number: 1, guestId: null, name: 'Cena', place: 'Club', scheduledAt: null,
  response: null, attended: false, reason: '', actorPlayerId: 'owner', at: '2026-12-12T18:00:00Z' }
const guest = { ...event, id: 'revision', number: 2, guestId: 'guest', name: 'Ana', response: 'Unknown' }
const baseline = { enabled: true, version: 2, event, guests: [guest], history: [guest, event] }
const response = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body })

it('muestra evento e historial sin escrituras cuando está deshabilitado', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => response({ ...baseline, enabled: false })))
  render(<ThirdTime tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Ver tercer tiempo' }))
  await screen.findByText('Cena · Club · Fecha sin definir')
  expect(screen.getByText(/Tercer tiempo en solo lectura/)).toBeInTheDocument()
  expect(screen.getByText(/Invitado: Ana/)).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Agregar invitado' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Editar Ana' })).not.toBeInTheDocument()
})

it('agrega invitado manual con CSRF y versión sin exigir cuenta', async () => {
  const fetch = vi.fn(async (url: string) => url === '/api/auth/csrf' ? response({ token: 'csrf' }) : response(baseline))
  vi.stubGlobal('fetch', fetch)
  render(<ThirdTime tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Ver tercer tiempo' }))
  fireEvent.change(await screen.findByLabelText('Nombre del invitado'), { target: { value: 'Sin cuenta' } })
  fireEvent.click(screen.getByRole('button', { name: 'Agregar invitado' }))
  await waitFor(() => expect(fetch).toHaveBeenCalledWith('/api/tournaments/cup/third-time/guests', expect.objectContaining({
    method: 'POST', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }),
    body: JSON.stringify({ name: 'Sin cuenta', response: 'NoAnswer', attended: false, reason: '', expectedVersion: 2 }),
  })))
})

it('corrige respuesta y asistencia con motivo y conserva el formulario ante conflicto', async () => {
  const fetch = vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    return options?.method === 'PUT' ? response({ message: 'El evento cambió. Recargá.' }, 409) : response(baseline)
  })
  vi.stubGlobal('fetch', fetch)
  render(<ThirdTime tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Ver tercer tiempo' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Editar Ana' }))
  fireEvent.change(screen.getByLabelText('Respuesta'), { target: { value: 'Yes' } })
  fireEvent.click(screen.getByLabelText('Asistencia confirmada'))
  fireEvent.change(screen.getByLabelText('Motivo del cambio del invitado'), { target: { value: 'Llegó al club' } })
  fireEvent.click(screen.getByRole('button', { name: 'Guardar invitado' }))
  await screen.findByRole('alert')
  expect(screen.getByLabelText('Motivo del cambio del invitado')).toHaveValue('Llegó al club')
  expect(fetch).toHaveBeenCalledWith('/api/tournaments/cup/third-time/guests/guest', expect.objectContaining({
    method: 'PUT', body: JSON.stringify({ name: 'Ana', response: 'Yes', attended: true, reason: 'Llegó al club', expectedVersion: 2 }),
  }))
})

it('retira datos privados al perder acceso', async () => {
  let allowed = true
  vi.stubGlobal('fetch', vi.fn(async () => response(allowed ? baseline : {}, allowed ? 200 : 403)))
  const lost = vi.fn()
  render(<ThirdTime tournamentId="cup" onAccessLost={lost} />)
  fireEvent.click(screen.getByRole('button', { name: 'Ver tercer tiempo' }))
  await screen.findByText('Cena · Club · Fecha sin definir')
  allowed = false
  fireEvent.click(screen.getByRole('button', { name: 'Recargar evento' }))
  await waitFor(() => expect(lost).toHaveBeenCalledOnce())
  expect(screen.queryByText('Cena · Club · Fecha sin definir')).not.toBeInTheDocument()
  expect(screen.queryByText(/Invitado: Ana/)).not.toBeInTheDocument()
})

it('recarga en solo lectura si se deshabilita durante una edición', async () => {
  let enabled = true
  vi.stubGlobal('fetch', vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (options?.method === 'POST') { enabled = false; return response({ code: 'module_read_only', message: 'Solo lectura' }, 403) }
    return response({ ...baseline, enabled })
  }))
  const lost = vi.fn()
  render(<ThirdTime tournamentId="cup" onAccessLost={lost} />)
  fireEvent.click(screen.getByRole('button', { name: 'Ver tercer tiempo' }))
  fireEvent.change(await screen.findByLabelText('Nombre del invitado'), { target: { value: 'Otro' } })
  fireEvent.click(screen.getByRole('button', { name: 'Agregar invitado' }))
  await screen.findByText(/Tercer tiempo en solo lectura/)
  expect(lost).not.toHaveBeenCalled()
  expect(screen.queryByLabelText('Nombre del invitado')).not.toBeInTheDocument()
})

const accounts = { total: 12, currency: 'ARS', pending: 0, entries: [],
  balances: [{ guestId: 'guest', paid: 12, share: 6, balance: 6, received: 0, sent: 0 },
    { guestId: 'other', paid: 0, share: 6, balance: -6, received: 0, sent: 0 }],
  suggestions: [{ from: 'other', to: 'guest', amount: 6 }] }
function setupAccounts(enabled = true) {
  const data = { ...baseline, enabled, accounts, guests: [guest, { ...guest, guestId: 'other', name: 'Sol' }] }
  const fetch = vi.fn(async (url: string) => url === '/api/auth/csrf' ? response({ token: 't' }) : response(data))
  vi.stubGlobal('fetch', fetch)
  render(<ThirdTime tournamentId="cup" initiallyOpen onAccessLost={vi.fn()} />)
  return fetch
}

it('envía una compra con participantes específicos y la versión del evento', async () => {
  const fetch = setupAccounts()
  fireEvent.click(await screen.findByText('Compras'))
  fireEvent.change(screen.getByLabelText('Concepto'), { target: { value: 'Pizza' } })
  fireEvent.change(screen.getByLabelText('Importe de la compra'), { target: { value: '8.01' } })
  fireEvent.change(screen.getByLabelText('Quién pagó'), { target: { value: 'guest' } })
  fireEvent.click(screen.getByLabelText(/Elegir un grupo fijo/))
  fireEvent.click(screen.getByLabelText('Sol'))
  fireEvent.click(screen.getByText('Registrar compra'))
  await screen.findByText('Cambios guardados.')
  expect(fetch).toHaveBeenCalledWith('/api/tournaments/cup/third-time/purchases', expect.objectContaining({
    method: 'POST', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 't' }),
    body: JSON.stringify({ detail: 'Pizza', amount: 8.01, currency: 'ARS', payer: 'guest', participants: ['other'], expectedVersion: 2 }),
  }))
})

it('permite cargar una parte de la transferencia sugerida sin enviarla al seleccionarla', async () => {
  const fetch = setupAccounts()
  fireEvent.click(await screen.findByText('Saldos'))
  fireEvent.click(screen.getByText('Cargar Sol → Ana'))
  expect(fetch).toHaveBeenCalledTimes(1)
  fireEvent.change(screen.getByLabelText('Importe transferido'), { target: { value: '2' } })
  fireEvent.click(screen.getByText('Registrar transferencia'))
  await screen.findByText('Cambios guardados.')
  expect(fetch).toHaveBeenCalledWith('/api/tournaments/cup/third-time/transfers', expect.objectContaining({
    body: JSON.stringify({ from: 'other', to: 'guest', amount: 2, expectedVersion: 2 }),
  }))
})

it('permite consultar saldos sin acciones de escritura en modo lectura', async () => {
  setupAccounts(false)
  fireEvent.click(await screen.findByText('Compras'))
  expect(screen.queryByText('Registrar compra')).toBeNull()
  fireEvent.click(screen.getByText('Saldos'))
  expect(screen.getByText(/Sol · Debe/)).toBeInTheDocument()
  expect(screen.queryByText('Registrar transferencia')).toBeNull()
})
