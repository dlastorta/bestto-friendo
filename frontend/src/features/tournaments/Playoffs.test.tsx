import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { Playoffs, PublicPlayoff } from './Playoffs'

afterEach(() => vi.unstubAllGlobals())
const response = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body })
const tournament = { id: 'cup', status: 'InProgress', lifecycleVersion: 2, matchesVersion: 3, resultsVersion: 4 }
const participants = [{ playerId: 'a', displayName: 'Ana' }, { playerId: 'b', displayName: 'Bruno' }, ...Array.from({length: 6}, (_, i) => ({ playerId: String(i), displayName: 'Jugador ' + i }))]
const match = { id: 'm', stage: 1, slot: 1, playerOneId: 'a', playerTwoId: 'b', version: 1, winnerId: 'a', results: [{ number: 1, outcome: 'PlayerOneWin', kind: 'Played', reason: 'Carga inicial', actorPlayerId: 'a', recordedAt: '2026-12-03T12:00:00Z' }] }
const bracket = { id: 'top', revision: 1, reason: 'Generación inicial', createdAt: '2026-12-03T12:00:00Z', actorPlayerId: 'a', startedAt: null, seedOrder: ['a', 'b'], sourcePositions: [1, 1], championId: null, matches: [match] }

it('requiere confirmación y envía CSRF y versiones al generar el Top', async () => {
  const saved = vi.fn()
  const request = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    return response({ tournament, participants, brackets: init?.method === 'POST' ? [bracket] : [] })
  })
  vi.stubGlobal('fetch', request)
  render(<Playoffs tournamentId="cup" onAccessLost={vi.fn()} onSaved={saved} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar / recargar Top 8' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Generar Top 8' }))
  expect(request.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(false)
  fireEvent.click(screen.getByRole('button', { name: 'Confirmar operación del Top' }))
  expect(await screen.findByText('Cuadro versión 1 · Preparado')).toBeInTheDocument()
  expect(request).toHaveBeenCalledWith('/api/tournaments/cup/playoffs/generate', expect.objectContaining({
    body: JSON.stringify({ expectedLifecycleVersion: 2, expectedMatchesVersion: 3, expectedResultsVersion: 4, reason: '' }),
    headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }),
  }))
  expect(saved).toHaveBeenCalledWith(tournament)
  expect(screen.getByRole('button', { name: 'Regenerar Top 8' })).toBeDisabled()
})

it('conserva el motivo y muestra el conflicto para recargar antes de regenerar', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    return init?.method === 'POST' ? response({ message: 'El torneo cambió. Recargá.' }, 409) : response({ tournament, participants, brackets: [bracket] })
  }))
  render(<Playoffs tournamentId="cup" onAccessLost={vi.fn()} onSaved={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar / recargar Top 8' }))
  fireEvent.change(await screen.findByLabelText('Motivo de regeneración'), { target: { value: 'Clasificación corregida' } })
  fireEvent.click(screen.getByRole('button', { name: 'Regenerar Top 8' }))
  fireEvent.click(screen.getByRole('button', { name: 'Confirmar operación del Top' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('El torneo cambió')
  expect(screen.getByLabelText('Motivo de regeneración')).toHaveValue('Clasificación corregida')
})

it('bloquea cambiar ganador después del avance y permite corregir con motivo', async () => {
  const request = vi.fn(async (url: string) => url === '/api/auth/csrf' ? response({ token: 'csrf' }) : response({
    tournament, participants, brackets: [{ ...bracket, startedAt: bracket.createdAt, matches: [match, { ...match, id: 'semi', stage: 2 }] }],
  }))
  vi.stubGlobal('fetch', request)
  render(<Playoffs tournamentId="cup" onAccessLost={vi.fn()} onSaved={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar / recargar Top 8' }))
  fireEvent.click((await screen.findAllByRole('button', { name: /Corregir resultado/ }))[0])
  const form = within(await screen.findByRole('form', { name: 'Resultado 1-1' }))
  expect(form.getByLabelText('Ganador')).toBeDisabled()
  expect(form.getByLabelText('Motivo de corrección')).toBeRequired()
  fireEvent.change(form.getByLabelText('Tipo'), { target: { value: 'Forfeit' } })
  fireEvent.change(form.getByLabelText('Motivo de corrección'), { target: { value: 'Fue abandono' } })
  fireEvent.click(form.getByRole('button', { name: 'Guardar resultado del Top' }))
  await waitFor(() => expect(request).toHaveBeenCalledWith('/api/tournaments/cup/playoffs/matches/m/result', expect.objectContaining({
    body: JSON.stringify({ expectedLifecycleVersion: 2, expectedMatchesVersion: 3, expectedResultsVersion: 4, outcome: 'PlayerOneWin', kind: 'Forfeit', reason: 'Fue abandono', expectedVersion: 1 }),
  })))
})

it.each([401, 403])('retira el cuadro privado al perder acceso (%s)', async status => {
  let revoked = false
  const lost = vi.fn()
  vi.stubGlobal('fetch', vi.fn(async () => revoked ? response({}, status) : response({ tournament, participants, brackets: [bracket] })))
  render(<Playoffs tournamentId="cup" onAccessLost={lost} onSaved={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar / recargar Top 8' }))
  await screen.findByText('Cuadro versión 1 · Preparado')
  revoked = true
  fireEvent.click(screen.getByRole('button', { name: 'Consultar / recargar Top 8' }))
  await waitFor(() => expect(lost).toHaveBeenCalledOnce())
  expect(screen.queryByText('Cuadro versión 1 · Preparado')).not.toBeInTheDocument()
})

it('muestra campeón y subcampeón públicos sin controles administrativos', () => {
  render(<PublicPlayoff data={{ seeds: ['a', 'b'], championId: 'a', matches: [{ ...match, stage: 3, kind: 'Played' }] }} name={id => id === 'a' ? 'Ana' : 'Bruno'} />)
  expect(screen.getByText(/Campeón:/)).toHaveTextContent('Campeón: Ana')
  expect(screen.getByText(/Subcampeón:/)).toHaveTextContent('Subcampeón: Bruno')
  expect(screen.queryByRole('button')).not.toBeInTheDocument()
})
