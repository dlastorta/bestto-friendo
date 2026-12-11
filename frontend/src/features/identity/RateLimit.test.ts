import { afterEach, expect, it, vi } from 'vitest'
import { csrfHeaders, identityRequest } from './api'
import { tournamentRequest } from '../tournaments/api'
import { deckRequest } from '../decks/api'
import { listGames } from '../games/api'

afterEach(() => vi.unstubAllGlobals())

it.each([
  () => identityRequest('/api/registrations'),
  () => tournamentRequest(),
  () => deckRequest(),
  () => listGames(),
  () => csrfHeaders(),
])('shows throttling without automatically retrying', async (request) => {
  const message = 'Demasiadas solicitudes. Esperá antes de intentar nuevamente.'
  const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: message }), {
    status: 429, headers: { 'Content-Type': 'application/problem+json', 'Retry-After': '60' },
  }))
  vi.stubGlobal('fetch', fetchMock)
  await expect(request()).rejects.toThrow(message)
  expect(fetchMock).toHaveBeenCalledTimes(1)
})
