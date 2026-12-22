export async function safeFetch(url: string, options?: RequestInit) {
  const access = url === '/api/me' || url.startsWith('/api/auth/')
  try {
    return await fetch(url, { ...options, signal: options?.signal ?? AbortSignal.timeout(access ? 60000 : 15000) })
  } catch (error) {
    if (options?.signal?.aborted) throw error
    if (access) throw new Error('No recibimos respuesta. Revisá tu conexión y tu correo antes de volver a intentar.')
    throw new Error('No recibimos respuesta. Revisá la conexión y actualizá los datos antes de reintentar.')
  }
}

export function failureMessage(response: Response, detail?: string) {
  const status = response.status
  if (status >= 500) {
    const id = response.headers?.get('X-Request-Id') ?? response.headers?.get('cf-ray')
    return 'El servicio no pudo completar la operación. Actualizá los datos antes de reintentar.' +
      (id && /^[a-z0-9:_-]{1,80}$/i.test(id) ? ' Referencia: ' + id : '')
  }
  if (status === 401) return 'Tu sesión venció. Volvé a ingresar.'
  if (status === 403) return 'Ya no tenés permiso para esta acción. Consultá al administrador.'
  if (status === 429) return 'Demasiadas solicitudes. Esperá antes de intentar nuevamente.'
  if (status === 404) return 'No encontramos esos datos. Actualizá la página y comprobá el enlace.'
  if (detail && typeof detail === 'string') return detail
  if (status === 409) return 'Los datos cambiaron. Recargá antes de guardar.'
  return 'Revisá los datos del formulario y volvé a intentar.'
}
