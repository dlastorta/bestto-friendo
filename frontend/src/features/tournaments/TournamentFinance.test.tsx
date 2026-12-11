import { afterEach, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { TournamentFinance } from './TournamentFinance'

afterEach(() => vi.unstubAllGlobals())
const baseline = { enabled: false, currency: 'ARS', entryFee: 100, version: 2, income: 120, expenses: 0, cashBalance: 120,
  participants: [{ displayName: 'Ana', balance: { playerId: 'player', paid: 120, exempt: 0, due: 0, credit: 20 } }],
  entries: [{ id: 'entry', kind: 'Payment', amount: 120, category: '', description: 'Pago presencial', at: '2026-12-07T12:00:00Z', actorPlayerId: 'owner', voidedAt: null, voidReason: null }] }
const response = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body })

it('mantiene saldos e historial en solo lectura sin acciones de escritura', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => response(baseline)))
  render(<TournamentFinance tournamentId="tournament" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar finanzas' }))
  expect(await screen.findByText('Ana')).toBeInTheDocument()
  expect(screen.getByText('20.00 ARS')).toBeInTheDocument()
  expect(screen.getByText(/Pago presencial/)).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Registrar movimiento' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Anular/ })).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Moneda del torneo')).not.toBeInTheDocument()
})

it('registra con CSRF y versión esperada y conserva el precio bloqueado', async () => {
  const requests = vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (options?.method === 'POST') return response({ ...baseline, enabled: true, version: 3 })
    return response({ ...baseline, enabled: true })
  })
  vi.stubGlobal('fetch', requests)
  render(<TournamentFinance tournamentId="tournament" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar finanzas' }))
  await screen.findByRole('button', { name: 'Registrar movimiento' })
  fireEvent.change(screen.getByLabelText('Jugador del movimiento'), { target: { value: 'player' } })
  fireEvent.change(screen.getByLabelText('Importe'), { target: { value: '12.50' } })
  fireEvent.change(screen.getByLabelText('Concepto'), { target: { value: 'Pago parcial' } })
  fireEvent.click(screen.getByRole('button', { name: 'Registrar movimiento' }))
  await waitFor(() => expect(requests).toHaveBeenCalledWith('/api/tournaments/tournament/finance/entries', expect.objectContaining({
    method: 'POST', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }),
    body: JSON.stringify({ kind: 'Payment', playerId: 'player', amount: 12.5, category: '', description: 'Pago parcial', expectedVersion: 2 }),
  })))
  expect(screen.queryByLabelText('Moneda del torneo')).not.toBeInTheDocument()
})

it('retira los datos privados cuando se pierde acceso al recargar', async () => {
  let allowed = true
  vi.stubGlobal('fetch', vi.fn(async () => response(allowed ? baseline : {}, allowed ? 200 : 403)))
  const lost = vi.fn()
  render(<TournamentFinance tournamentId="tournament" onAccessLost={lost} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar finanzas' }))
  await screen.findByText('Ana')
  allowed = false
  fireEvent.click(screen.getByRole('button', { name: 'Consultar finanzas' }))
  await waitFor(() => expect(lost).toHaveBeenCalledOnce())
  expect(screen.queryByText('Ana')).not.toBeInTheDocument()
  expect(screen.queryByText(/Pago presencial/)).not.toBeInTheDocument()
})
