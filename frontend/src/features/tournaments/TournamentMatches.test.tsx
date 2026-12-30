import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { TournamentMatches } from './TournamentMatches'

afterEach(() => vi.unstubAllGlobals())
const response = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body })
const match = { id: 'match', round: 1, playerOneId: 'one', playerTwoId: 'two', version: 0, result: null }
const players = [{ playerId: 'one', displayName: 'Ana' }, { playerId: 'two', displayName: 'Bruno' }]

it('crea una partida y corrige su resultado con versiones, CSRF e historial', async () => {
  let current: Record<string, unknown> = match
  const request = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (url.endsWith('/participants')) return response(players)
    if (url.endsWith('/result')) {
      const body = JSON.parse(init!.body as string)
      const result = { number: Number(current.version) + 1, ...body, actorPlayerId: 'one', recordedAt: '2026-11-26T10:00:00Z', playerOnePoints: 2, playerTwoPoints: 2 }
      current = { ...match, version: result.number, result, history: [result] }
      return response(current)
    }
    if (url.endsWith('/match') || init?.method === 'POST') return response(current)
    return response([current])
  })
  vi.stubGlobal('fetch', request)
  const { rerender } = render(<TournamentMatches tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar partidas' }))
  await screen.findByText('Ana vs Bruno')
  fireEvent.click(screen.getByText('Crear partida manual'))
  fireEvent.change(screen.getByLabelText('Jugador 1'), { target: { value: 'one' } })
  fireEvent.change(screen.getByLabelText('Jugador 2'), { target: { value: 'two' } })
  fireEvent.click(screen.getByRole('button', { name: 'Crear partida' }))
  await waitFor(() => expect(screen.getByRole('button', { name: 'Empate' })).toBeEnabled())
  fireEvent.click(screen.getByRole('button', { name: 'Empate' }))
  await screen.findByText('Deshacer')
  expect(screen.queryByRole('dialog')).toBeNull()
  fireEvent.click(await screen.findByRole('button', { name: /Corregir resultado ·/ }))
  expect(await screen.findByRole('button', { name: 'Corregir resultado' })).toBeDisabled()
  fireEvent.change(screen.getByLabelText('Motivo de la corrección o nota'), { target: { value: 'Corrección confirmada' } })
  fireEvent.click(screen.getByRole('button', { name: 'Corregir resultado' }))
  await waitFor(() => expect(screen.queryByLabelText('Motivo de la corrección o nota')).toBeNull())
  expect(screen.queryByText(/Versión 2/)).toBeNull()
  rerender(<TournamentMatches historyOnly tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(await screen.findByRole('button', { name: /Ver historial ·/ }))
  await screen.findByText('Versión 2 · Corrección confirmada')
  expect(request).toHaveBeenCalledWith('/api/tournaments/cup/matches/match/result', expect.objectContaining({
    body: JSON.stringify({ outcome: 'Draw', kind: 'Played', reason: 'Corrección confirmada', expectedVersion: 1 }),
    headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }),
  }))
})

it('conserva la corrección ante conflicto sin mostrarla como guardada', async () => {
  const result = { number: 1, outcome: 'Draw', kind: 'Played', reason: 'Inicial', actorPlayerId: 'one', recordedAt: '', playerOnePoints: 1, playerTwoPoints: 1 }
  const current = { ...match, version: 1, result, history: [result] }
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (url.endsWith('/participants')) return response(players)
    if (url.endsWith('/result')) return response({ message: 'El resultado cambió. Recargá.' }, 409)
    return response(url.endsWith('/match') ? current : [current])
  }))
  render(<TournamentMatches tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar partidas' }))
  fireEvent.click(await screen.findByRole('button', { name: /Corregir resultado ·/ }))
  await screen.findByRole('button', { name: 'Corregir resultado' })
  fireEvent.change(screen.getByLabelText('Motivo de la corrección o nota'), { target: { value: 'Pendiente' } })
  fireEvent.click(screen.getByRole('button', { name: 'Corregir resultado' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('El resultado cambió')
  expect(screen.getByLabelText('Motivo de la corrección o nota')).toHaveValue('Pendiente')
  expect(screen.queryByText(/Versión 2/)).not.toBeInTheDocument()
})

it.each([401, 403])('cierra el acceso privado con HTTP %s', async status => {
  const lost = vi.fn()
  vi.stubGlobal('fetch', vi.fn(async () => response({}, status)))
  render(<TournamentMatches tournamentId="cup" onAccessLost={lost} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar partidas' }))
  await waitFor(() => expect(lost).toHaveBeenCalledOnce())
})

it('mantiene la ronda histórica al corregir y escribe solo la partida elegida', async () => {
  const result = { number: 1, outcome: 'Draw', kind: 'Played', reason: 'Inicial', actorPlayerId: 'one', recordedAt: '', playerOnePoints: 1, playerTwoPoints: 1 }
  let previous = { ...match, version: 1, result, history: [result] }
  const request = vi.fn(async (url: string) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (url.endsWith('/participants')) return response(players)
    if (url.endsWith('/match')) return response(previous)
    if (url.endsWith('/result')) {
      const next = { ...result, number: 2, reason: 'Revisión' }
      previous = { ...previous, version: 2, result: next, history: [result, next] }
      return response(previous)
    }
    return response([previous, { ...match, id: 'current', round: 2 }])
  })
  vi.stubGlobal('fetch', request)
  render(<TournamentMatches autoLoad tournamentId="cup" onAccessLost={vi.fn()} />)
  await screen.findByRole('heading', { name: /Ronda 2 ·/ })
  expect(screen.queryByRole('button', { name: /Corregir resultado ·/ })).toBeNull()
  fireEvent.change(screen.getByLabelText('Ver ronda'), { target: { value: '1' } })
  fireEvent.click(screen.getByRole('button', { name: /Corregir resultado ·/ }))
  fireEvent.change(await screen.findByLabelText('Motivo de la corrección o nota'), { target: { value: 'Revisión' } })
  fireEvent.click(screen.getByRole('button', { name: 'Corregir resultado' }))
  await waitFor(() => expect(screen.queryByLabelText('Motivo de la corrección o nota')).toBeNull())
  expect(screen.getByLabelText('Ver ronda')).toHaveValue('1')
  expect(request.mock.calls.filter(([url]) => url.endsWith('/result'))).toEqual([
    [expect.stringMatching(/matches\/match\/result$/), expect.objectContaining({ method: 'POST' })],
  ])
})

it('confirma el retiro junto al resultado en una sola escritura y descarta la selección al cancelar', async () => {
  const request = vi.fn(async (url: string, init?: RequestInit) => {
    if (url.endsWith('/csrf')) return response({ token: 'csrf' })
    if (url.endsWith('/participants')) return response(players)
    if (init?.method === 'POST') return response({ ...match, version: 1, nextAction: 'Finish' })
    return response([{ ...match, matchesVersion: 7 }])
  })
  vi.stubGlobal('fetch', request)
  render(<TournamentMatches autoLoad tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(await screen.findByLabelText('Resultado con retiro'))
  fireEvent.click(screen.getByLabelText('Gana Ana'))
  fireEvent.click(screen.getByLabelText('Retirar a Ana'))
  fireEvent.click(screen.getByText('Cancelar'))
  fireEvent.click(screen.getByLabelText('Resultado con retiro'))
  fireEvent.click(screen.getByLabelText('Gana Ana'))
  expect(screen.getByLabelText('Retirar a Ana')).not.toBeChecked()
  fireEvent.click(screen.getByLabelText('Retirar a Bruno'))
  fireEvent.click(screen.getByText('Confirmar'))
  await screen.findByText('Finalizar torneo')
  const writes = request.mock.calls.filter(([, init]) => init?.method === 'POST')
  expect(writes).toHaveLength(1)
  expect(JSON.parse(String(writes[0][1]?.body))).toMatchObject({ outcome: 'PlayerOneWin', withdrawPlayerIds: ['two'], expectedMatchesVersion: 7 })
})

it('muestra pendientes antes de los controles manuales', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) => response(url.endsWith('/participants') ? players : [match])))
  render(<TournamentMatches autoLoad tournamentId="cup" onAccessLost={vi.fn()} />)
  const first = await screen.findByRole('button', { name: 'Gana Ana' })
  expect(first.compareDocumentPosition(screen.getByText('Crear partida manual')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
})

it('guarda al tocar y permite corregir con motivo tras el avance sin regenerar cruces', async () => {
  const saved = { ...match, version: 1, generatedRound: 2, result: { outcome: 'PlayerOneWin', kind: 'Played' } }
  let writes = 0
  const request = vi.fn(async (url: string, init?: RequestInit) => {
    if (url.endsWith('/csrf')) return response({ token: 'csrf' })
    if (url.endsWith('/participants')) return response(players)
    if (init?.method === 'POST') { writes++; return response(saved) }
    return response(writes ? [saved, { ...match, round: 2, id: 'next' }] : [match])
  })
  vi.stubGlobal('fetch', request)
  render(<TournamentMatches autoLoad tournamentId="cup" onAccessLost={vi.fn()} />)
  fireEvent.click(await screen.findByRole('button', { name: 'Gana Ana' }))
  await screen.findByText(/Se generó la ronda 2/)
  expect(writes).toBe(1)
  fireEvent.click(screen.getByText('Deshacer'))
  expect(screen.getByText(/se conservan los cruces/i)).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Corregir resultado' })).toBeDisabled()
  fireEvent.change(screen.getByLabelText('Resultado'), { target: { value: 'PlayerTwoWin' } })
  fireEvent.change(screen.getByLabelText('Motivo de la corrección o nota'), { target: { value: 'Error de carga' } })
  fireEvent.click(screen.getByRole('button', { name: 'Corregir resultado' }))
  await waitFor(() => expect(writes).toBe(2))
  const posts = request.mock.calls.filter(([, init]) => init?.method === 'POST')
  expect(posts.map(([url]) => url)).toEqual(Array(2).fill('/api/tournaments/cup/matches/match/result'))
  expect(JSON.parse(String(posts[1][1]?.body))).toMatchObject({ expectedVersion: 1, reason: 'Error de carga', outcome: 'PlayerTwoWin' })
})
