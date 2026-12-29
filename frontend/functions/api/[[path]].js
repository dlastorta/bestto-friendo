const legacy = 'https://bestto-friendo.pages.dev'
const custom = 'https://besttofriendo.com'
const api = 'https://bestto-friendo-api-staging.onrender.com'
const headers = { 'Strict-Transport-Security': 'max-age=86400', 'Cache-Control': 'private, no-store', 'X-Content-Type-Options': 'nosniff' }
const reject = status => new Response(null, { status, headers })

export async function onRequest({ request, env }) {
  const { origin, pathname, search } = new URL(request.url)
  const site = origin === custom ? custom : legacy
  const deckFilter = origin === custom && pathname === '/api/decks' && request.method === 'GET' &&
    /^\?(archived=(true|false)(&gameId=[a-f0-9-]{36})?|gameId=[a-f0-9-]{36})$/i.test(search)
  if (origin !== site || (search && !deckFilter && !(pathname === '/api/tournaments' && request.method === 'GET' &&
    /^\?gameId=[a-f0-9-]{36}$/i.test(search)))) return reject(404)
  const health = pathname === '/api/health/live' || pathname === '/api/health/ready'
  const account = /^\/api\/auth\/(login|logout|confirmation|recovery|activate|confirm-email|reset-password)$/.test(pathname)
  const workspace = origin === custom
    ? /^\/api\/(games|tournaments|decks|registrations)(\/[a-zA-Z0-9-]+)*$/.test(pathname) && !/\/publication(\/|$)/i.test(pathname)
    : /^\/api\/(games|tournaments)(\/[a-zA-Z0-9-]+)*$/.test(pathname) && !/\/(registration-link|publication)(\/|$)/i.test(pathname)
  if (!health && !account && !workspace && pathname !== '/api/me' && pathname !== '/api/auth/csrf') return reject(404)
  const methods = account ? ['POST'] : workspace ? ['GET', 'POST', 'PUT'] : pathname === '/api/me' ? ['GET', 'PUT'] : ['GET']
  if (!methods.includes(request.method)) return reject(405)
  const write = request.method !== 'GET'

  const upstream = new Headers({ Accept: 'application/json' })
  if (!health) {
    if (!env.PAGES_KEY || env.PAGES_KEY.length < 32) return reject(503)
    upstream.set('X-Pages-Key', env.PAGES_KEY)
    const address = request.headers.get('CF-Connecting-IP')
    if (address) upstream.set('X-Pages-Client-IP', address)
    const cookies = (request.headers.get('Cookie') || '').split(';').map(c => c.trim())
      .filter(c => /^__Host-BF(Session|Csrf)=/.test(c))
    if (cookies.length) upstream.set('Cookie', cookies.join('; '))
  }
  if (write) {
    if (request.headers.get('Origin') !== site) return reject(403)
    const type = request.headers.get('Content-Type') || ''
    if (/^\/api\/tournaments\/[a-f0-9-]{36}\/finance\/entries\/[a-f0-9-]{36}\/receipts$/i.test(pathname)) {
      if (!['application/pdf', 'image/png', 'image/jpeg'].includes(type)) return reject(415)
      if (Number(request.headers.get('Content-Length')) > 5 * 1024 * 1024) return reject(413)
      for (const name of ['X-Receipt-Name', 'X-Receipt-Reason', 'X-Finance-Version'])
        upstream.set(name, request.headers.get(name) || '')
      upstream.set('Content-Type', type)
    } else {
      if (!/^application\/json(;|$)/i.test(type)) return reject(415)
      upstream.set('Content-Type', 'application/json')
    }
    upstream.set('Origin', site)
    upstream.set('X-CSRF-TOKEN', request.headers.get('X-CSRF-TOKEN') || '')
  }

  try {
    const result = await fetch(api + pathname + search, {
      method: request.method, headers: upstream, redirect: 'manual', cache: 'no-store',
      body: write ? request.body : undefined,
    })
    if (result.status >= 300 && result.status < 400) return reject(502)
    const output = new Headers(headers)
    for (const name of ['Content-Type', 'Retry-After', 'Content-Disposition', 'Content-Security-Policy']) {
      if (result.headers.has(name)) output.set(name, result.headers.get(name))
    }
    if (!health) {
      for (const cookie of result.headers.getAll('Set-Cookie')) {
        if (/^__Host-BF(Session|Csrf)=/.test(cookie)) output.append('Set-Cookie', cookie)
      }
    }
    return new Response(result.body, { status: result.status, headers: output })
  } catch {
    return reject(502)
  }
}
