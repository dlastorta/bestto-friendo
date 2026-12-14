const site = 'https://bestto-friendo.pages.dev'
const api = 'https://bestto-friendo-api-staging.onrender.com'
const headers = { 'Cache-Control': 'private, no-store', 'X-Content-Type-Options': 'nosniff' }
const reject = status => new Response(null, { status, headers })

export async function onRequest({ request, env }) {
  const { origin, pathname, search } = new URL(request.url)
  if (origin !== site || search) return reject(404)
  const health = pathname === '/api/health/live' || pathname === '/api/health/ready'
  const write = pathname === '/api/auth/login' || pathname === '/api/auth/logout'
  if (!health && !write && pathname !== '/api/me' && pathname !== '/api/auth/csrf') return reject(404)
  if (request.method !== (write ? 'POST' : 'GET')) return reject(405)

  const upstream = new Headers({ Accept: 'application/json' })
  if (!health) {
    if (!env.PAGES_KEY || env.PAGES_KEY.length < 32) return reject(503)
    upstream.set('X-Pages-Key', env.PAGES_KEY)
    const cookies = (request.headers.get('Cookie') || '').split(';').map(c => c.trim())
      .filter(c => /^__Host-BF(Session|Csrf)=/.test(c))
    if (cookies.length) upstream.set('Cookie', cookies.join('; '))
  }
  if (write) {
    if (request.headers.get('Origin') !== site) return reject(403)
    if (!/^application\/json(;|$)/i.test(request.headers.get('Content-Type') || '')) return reject(415)
    upstream.set('Origin', site)
    upstream.set('Content-Type', 'application/json')
    upstream.set('X-CSRF-TOKEN', request.headers.get('X-CSRF-TOKEN') || '')
  }

  try {
    const result = await fetch(api + pathname, {
      method: request.method, headers: upstream, redirect: 'manual', cache: 'no-store',
      body: write ? request.body : undefined,
    })
    if (result.status >= 300 && result.status < 400) return reject(502)
    const output = new Headers(headers)
    for (const name of ['Content-Type', 'Retry-After']) {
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
