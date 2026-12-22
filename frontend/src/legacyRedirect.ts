export function redirectLegacySite(location: Pick<Location, 'href' | 'replace'>): boolean {
  const url = new URL(location.href)
  if (url.hostname !== 'bestto-friendo.pages.dev' || url.pathname === '/api' || url.pathname.startsWith('/api/')) {
    return false
  }

  // Keep the fragment (including activation links) in the browser.
  location.replace('https://besttofriendo.com' + url.pathname + url.search + url.hash)
  return true
}
