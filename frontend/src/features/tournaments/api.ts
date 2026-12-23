import { safeFetch, failureMessage } from '../request'
import { AuthenticationError, csrfHeaders } from '../identity/api'

export type TournamentRules = { winPoints: number; drawPoints: number; lossPoints: number; byesEnabled: boolean; byePoints: number; maximumByesPerParticipant: number; tieBreakers: string[] }
export type Tournament = { format?: import('./TournamentFormat').Format | null; id: string; name: string; gameId: string; status: string; rulesVersion: number; rules: TournamentRules | null; participationVersion?: number; startedAt?: string | null; startedRules?: TournamentRules | null; matchesVersion?: number; resultsVersion?: number; lifecycleVersion?: number; finishedAt?: string | null; publishedAt?: string | null; publicationVersion?: number; hasPlayoff?: boolean }
export class TournamentPermissionError extends Error {}

export async function tournamentRequest<T>(path = '', body?: unknown, method = body ? 'POST' : 'GET'): Promise<T> {
  const response = await safeFetch(`/api/tournaments${path}`, {
    method, credentials: 'same-origin', cache: 'no-store',
    headers: body ? await csrfHeaders() : { Accept: 'application/json' },
    ...(body ? { body: JSON.stringify(body) } : {}),
  })
  if (response.status === 401) throw new AuthenticationError()
  if (response.status === 403) throw new TournamentPermissionError('Necesitás el rol de organizador.')
  if (!response.ok) {
    const error = await response.json().catch(() => ({})) as { message?: string; title?: string; errors?: Record<string, string[]> }
    throw new Error(failureMessage(response, error?.message ?? Object.values(error?.errors ?? {}).flat()[0] ?? error?.title))
  }
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}
