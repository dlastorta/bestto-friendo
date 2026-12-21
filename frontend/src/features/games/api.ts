import { safeFetch, failureMessage } from '../request'
import { csrfHeaders } from '../identity/api'

export type GameFaction = {
  disabled?: boolean
  id: string
  name: string
}

export type Game = {
  version?: number
  id: string
  name: string
  minimumFactions: number
  maximumFactions: number
  factions: GameFaction[]
}

export type CreateGamePayload = {
  name: string
  factions: string[]
  minimumFactions: number
  maximumFactions: number
}

export class GameApiError extends Error {
  constructor(message: string, readonly status: number) {
    super(message)
    this.name = 'GameApiError'
  }
}

function getErrorMessage(payload: unknown): string | undefined {
  if (typeof payload !== 'object' || payload === null) return undefined
  if ('message' in payload && typeof payload.message === 'string') return payload.message
  if ('errors' in payload && typeof payload.errors === 'object' && payload.errors !== null) {
    const lists = Object.values(payload.errors).filter(Array.isArray) as string[][]
    return lists.flat()[0]
  }
  return 'title' in payload && typeof payload.title === 'string' ? payload.title : undefined
}

async function fromApi<T>(response: Response): Promise<T> {
  const payload: unknown = await response.json().catch(() => null)
  if (!response.ok) {
    throw new GameApiError(failureMessage(response, getErrorMessage(payload)), response.status)
  }
  return payload as T
}

const alphabetical = new Intl.Collator('es', { sensitivity: 'accent', numeric: true })

function sortFactions(game: Game): Game {
  return { ...game, factions: [...(game.factions ?? [])].sort((a, b) => alphabetical.compare(a.name, b.name)) }
}

export async function listGames(): Promise<Game[]> {
  const games = await fromApi<Game[]>(await safeFetch('/api/games', {
    headers: { Accept: 'application/json' },
  }))
  return games.map(sortFactions)
}

export async function editGame(game: Game, factions: { id: string | null; name: string; disabled: boolean }[],
  minimumFactions: number, maximumFactions: number): Promise<Game> {
  return sortFactions(await fromApi<Game>(await safeFetch('/api/games/' + game.id, {
    method: 'PUT',
    headers: { ...await csrfHeaders(), Accept: 'application/json' },
    body: JSON.stringify({ expectedVersion: game.version, minimumFactions, maximumFactions, factions }),
  })))
}

export async function createGame(payload: CreateGamePayload): Promise<Game> {
  return sortFactions(await fromApi<Game>(await safeFetch('/api/games', {
    method: 'POST',
    headers: { ...await csrfHeaders(), Accept: 'application/json' },
    body: JSON.stringify(payload),
  })))
}
