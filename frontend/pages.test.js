// @vitest-environment node
import { readFileSync } from 'node:fs'
import { afterEach, expect, it, vi } from 'vitest'
import { onRequest } from './functions/api/[[path]].js'

const site = 'https://bestto-friendo.pages.dev'
const env = { PAGES_KEY: 'x'.repeat(48) }
const request = (path, init) => new Request(site + path, init)
afterEach(() => vi.unstubAllGlobals())

it('permite gestión privada, comprobantes y filtros sin habilitar publicaciones ni invitaciones', async () => {
  const id = '00112233-4455-6677-8899-aabbccddeeff'
  const response = new Response('{}')
  response.headers.getAll = () => []
  const fetch = vi.fn(async () => response)
  vi.stubGlobal('fetch', fetch)
  const path = '/api/tournaments/' + id
  const post = { method: 'POST', headers: { Origin: site, 'Content-Type': 'application/json' } }
  for (const url of [path + '/publication', path + '/registration-link', '/api/auth/register', '/api/auth/google/start'])
    expect((await onRequest({ env, request: request(url, post) })).status).toBe(404)
  expect(fetch).not.toHaveBeenCalled()
  for (const url of [path + '/guests', path + '/third-time/guests', '/api/auth/confirmation'])
    expect((await onRequest({ env, request: request(url, post) })).status).toBe(200)
  await onRequest({ env, request: request('/api/tournaments?gameId=' + id) })
  expect(fetch.mock.calls.at(-1)[0]).toContain('?gameId=' + id)
  const url = path + '/finance/entries/' + id + '/receipts'
  const upload = { method: 'POST', headers: { Origin: site, 'Content-Type': 'image/png', 'X-Finance-Version': '3' } }
  expect((await onRequest({ env, request: request(url, upload) })).status).toBe(200)
  expect(fetch.mock.calls.at(-1)[1].headers.get('X-Finance-Version')).toBe('3')
  expect((await onRequest({ env, request: request(path + '/guests', upload) })).status).toBe(415)
})

it('rechaza previews, rutas privadas, falta de clave y escrituras de otro origen', async () => {
  const fetch = vi.fn()
  vi.stubGlobal('fetch', fetch)
  for (const req of [
    new Request('https://preview.bestto-friendo.pages.dev/api/me'),
    request('/api/auth/register', { method: 'POST' }),
    request('/api/platform/clients'),
    request('/api/auth/login', { method: 'POST', headers: { Origin: 'https://other.test' } }),
    request('/api/health/ready?token=x'),
  ]) expect((await onRequest({ request: req, env })).status).toBeGreaterThanOrEqual(400)
  expect((await onRequest({ request: request('/api/me'), env: {} })).status).toBe(503)
  expect(fetch).not.toHaveBeenCalled()
})

it('filtra cookies, claves y cabeceras del proxy en ambas direcciones', async () => {
  const response = new Response('{}')
  response.headers.getAll = () => ['__Host-BFCsrf=ok; Secure; HttpOnly; Path=/', 'other=bad']
  const fetch = vi.fn(async () => response)
  vi.stubGlobal('fetch', fetch)
  const result = await onRequest({ env, request: request('/api/auth/csrf', { headers: {
    Cookie: 'other=1; __Host-BFSession=2', 'X-Pages-Key': 'fake', 'X-Forwarded-For': '10.0.0.1',
  } }) })
  const [url, options] = fetch.mock.calls[0]
  expect(url).toBe('https://bestto-friendo-api-staging.onrender.com/api/auth/csrf')
  expect(options.headers.get('Cookie')).toBe('__Host-BFSession=2')
  expect(options.headers.get('X-Pages-Key')).toBe(env.PAGES_KEY)
  expect(options.headers.has('X-Forwarded-For')).toBe(false)
  expect(result.headers.get('Cache-Control')).toContain('no-store')
  expect(result.headers.get('Set-Cookie')).toBe('__Host-BFCsrf=ok; Secure; HttpOnly; Path=/')
})

it('no filtra credenciales en sondas ni sigue redirecciones', async () => {
  const fetch = vi.fn(async () => Response.redirect('https://other.test'))
  vi.stubGlobal('fetch', fetch)
  const req = request('/api/health/live', { headers: { Cookie: '__Host-BFSession=2' } })
  expect((await onRequest({ request: req, env })).status).toBe(502)
  const options = fetch.mock.calls[0][1]
  expect(options.redirect).toBe('manual')
  expect(options.headers.has('Cookie')).toBe(false)
  expect(options.headers.has('X-Pages-Key')).toBe(false)
})

it('limita el dominio propio a la beta y valida el origen en cada escritura', async () => {
  const origin = 'https://besttofriendo.com'
  const response = new Response('{}')
  response.headers.getAll = () => []
  const fetch = vi.fn(async () => response)
  vi.stubGlobal('fetch', fetch)
  const post = { method: 'POST', headers: { Origin: origin, 'Content-Type': 'application/json' } }
  const call = (path, options) => onRequest({ env, request: new Request(origin + path, options) })
  expect((await call('/api/auth/activate', { ...post, headers: { Origin: site } })).status).toBe(403)
  expect((await call('/api/auth/activate')).status).toBe(405)
  expect((await call('/api/auth/register', post)).status).toBe(404)
  expect((await call('/api/auth/confirmation', { ...post, headers: { Origin: site } })).status).toBe(403)
  expect((await call('/api/tournaments/id/publication', post)).status).toBe(404)
  expect(fetch).not.toHaveBeenCalled()
  expect((await call('/api/auth/confirmation', post)).status).toBe(200)
  expect(fetch.mock.calls[0][1].headers.get('Origin')).toBe(origin)
  expect((await call('/api/decks?archived=false')).status).toBe(200)
  expect((await call('/api/auth/activate', post)).status).toBe(200)
  expect((await call('/api/registrations')).status).toBe(200)
})

it('solo reenvía la IP establecida por Cloudflare', async () => {
  const response = new Response('{}')
  response.headers.getAll = () => []
  const fetch = vi.fn(async () => response)
  vi.stubGlobal('fetch', fetch)
  const headers = { 'X-Pages-Client-IP': '192.0.2.1', 'CF-Connecting-IP': '2001:db8::1' }
  await onRequest({ env, request: request('/api/me', { headers }) })
  expect(fetch.mock.calls[0][1].headers.get('X-Pages-Client-IP')).toBe('2001:db8::1')
  delete headers['CF-Connecting-IP']
  await onRequest({ env, request: request('/api/me', { headers }) })
  expect(fetch.mock.calls[1][1].headers.has('X-Pages-Client-IP')).toBe(false)
})

it('limita HSTS al dominio actual por un día', () => {
  expect(readFileSync('public/_headers', 'utf8')).toMatch(/^  Strict-Transport-Security: max-age=86400\r?$/m)
})
