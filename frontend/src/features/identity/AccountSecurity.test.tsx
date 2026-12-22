import { StrictMode } from 'react'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { AccountSecurity } from './AccountSecurity'

afterEach(() => { vi.unstubAllGlobals(); window.history.replaceState(null, '', '/') })
const response = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body })

it('recibe un enlace en la pestaña abierta y retira el token sin recargar ni confirmarlo automáticamente', async () => {
  const request = vi.fn(async (url: string) => response(url.endsWith('/csrf') ? { token: 'csrf' } : { google: false }, url.endsWith('/confirm-email') ? 204 : 200))
  vi.stubGlobal('fetch', request)
  render(<AccountSecurity signedIn={false} onSessionEnded={vi.fn()} />)
  window.history.replaceState(null, '', '/#account-confirm?email=late%40example.test&token=late-token')
  fireEvent(window, new HashChangeEvent('hashchange'))
  expect(window.location.hash).toBe('')
  expect(screen.getByLabelText('Email para recuperar o verificar')).toHaveValue('late@example.test')
  expect(request).not.toHaveBeenCalledWith('/api/auth/confirm-email', expect.anything())
  fireEvent.click(screen.getByRole('button', { name: 'Confirmar mi email' }))
  expect(await screen.findByText('Email verificado. Ya podés iniciar sesión.')).toBeInTheDocument()
  expect(request).toHaveBeenCalledWith('/api/auth/confirm-email', expect.objectContaining({ body: JSON.stringify({ email: 'late@example.test', token: 'late-token' }) }))
})

it('conserva el enlace en StrictMode, lo retira de la URL y confirma solo mediante acción con CSRF', async () => {
  window.location.hash = 'account-confirm?email=ana%40example.test&token=private-token'
  const request = vi.fn(async (url: string) => response(url.endsWith('/csrf') ? { token: 'csrf' } : { google: false }, url.endsWith('/confirm-email') ? 204 : 200))
  vi.stubGlobal('fetch', request)
  render(<StrictMode><AccountSecurity signedIn={false} onSessionEnded={vi.fn()} /></StrictMode>)
  expect(window.location.hash).toBe('')
  expect(request).not.toHaveBeenCalledWith('/api/auth/confirm-email', expect.anything())
  fireEvent.click(screen.getByRole('button', { name: 'Confirmar mi email' }))
  expect(await screen.findByText('Email verificado. Ya podés iniciar sesión.')).toBeInTheDocument()
  expect(request).toHaveBeenCalledWith('/api/auth/confirm-email', expect.objectContaining({ method: 'POST',
    headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }), body: JSON.stringify({ email: 'ana@example.test', token: 'private-token' }) }))
  expect(screen.queryByRole('button', { name: 'Confirmar mi email' })).not.toBeInTheDocument()
})

it('recupera contraseña y elimina la sesión local sin iniciar sesión automáticamente', async () => {
  window.location.hash = 'account-reset?email=ana%40example.test&token=reset-token'
  vi.stubGlobal('fetch', vi.fn(async (url: string) => response(url.endsWith('/csrf') ? { token: 'csrf' } : {}, url.endsWith('/reset-password') ? 204 : 200)))
  const ended = vi.fn()
  render(<AccountSecurity signedIn={false} onSessionEnded={ended} />)
  fireEvent.change(screen.getByLabelText('Nueva contraseña'), { target: { value: 'a new long password' } })
  fireEvent.click(screen.getByRole('button', { name: 'Guardar nueva contraseña' }))
  expect(await screen.findByText('Contraseña actualizada. Iniciá sesión nuevamente.')).toBeInTheDocument()
  expect(ended).toHaveBeenCalledOnce()
})

it('no permite quitar Google si es el único acceso y muestra recuperación por correo', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) => response(url.endsWith('/providers') ? { google: true } : { hasGoogle: true, hasPassword: false })))
  render(<AccountSecurity signedIn onSessionEnded={vi.fn()} />)
  expect(await screen.findByRole('button', { name: 'Desvincular Google y cerrar sesiones' })).toBeDisabled()
  expect(screen.getByRole('button', { name: 'Recuperar contraseña' })).toBeEnabled()
})

it('mantiene la respuesta de reenvío genérica y muestra errores de token sin cerrar una sesión', async () => {
  const request = vi.fn(async (url: string) => response(url.endsWith('/csrf') ? { token: 'csrf' } : {}, url.endsWith('/confirmation') ? 204 : 200))
  vi.stubGlobal('fetch', request)
  render(<AccountSecurity signedIn={false} onSessionEnded={vi.fn()} />)
  fireEvent.change(screen.getByLabelText('Email para recuperar o verificar'), { target: { value: 'unknown@example.test' } })
  fireEvent.click(screen.getByRole('button', { name: 'Reenviar verificación' }))
  await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Si la cuenta necesita verificación'))
})

it('activa una invitación con un solo enlace y sin solicitar recuperación', async () => {
  window.history.replaceState(null, '', '/#account-confirm?email=ana%40example.test&token=test')
  const request = vi.fn(async (url: string) => url.endsWith('/csrf') ? response({ token: 'csrf' }) : response(null, 204))
  vi.stubGlobal('fetch', request)
  render(<AccountSecurity privateBeta signedIn={false} onSessionEnded={vi.fn()} />)
  expect(window.location.hash).toBe('')
  expect(request).not.toHaveBeenCalled()
  fireEvent.change(screen.getByLabelText('Nueva contraseña'), { target: { value: 'password for test' } })
  fireEvent.click(screen.getByText('Verificar email y crear contraseña'))
  await screen.findByText(/Email verificado/)
  expect(request.mock.calls.map(([url]) => url)).toEqual(['/api/auth/csrf', '/api/auth/activate'])
})

it('conserva el email tras un fallo de conexión y permite reintentar sin duplicar el envío', async () => {
  const request = vi.fn(async (url: string) => url.endsWith('/csrf') ? response({ token: 'csrf' }) : response(null, 204))
  request.mockRejectedValueOnce(new Error('offline'))
  vi.stubGlobal('fetch', request)
  render(<AccountSecurity privateBeta signedIn={false} onSessionEnded={vi.fn()} />)
  const field = screen.getByLabelText('Email para recuperar o verificar')
  fireEvent.change(field, { target: { value: 'ana@example.test' } })
  fireEvent.click(screen.getByText('Solicitar verificación'))
  await screen.findByRole('alert')
  expect(field).toHaveValue('ana@example.test')
  fireEvent.click(screen.getByText('Solicitar verificación'))
  await screen.findByText(/Si tu email está invitado/)
  expect(request.mock.calls.filter(([url]) => url.endsWith('/confirmation'))).toHaveLength(1)
})

it('espera una respuesta lenta de acceso sin repetir la solicitud', async () => {
  vi.useFakeTimers()
  const timeout = vi.spyOn(AbortSignal, 'timeout')
  try {
    const request = vi.fn(async (url: string) => {
      if (url.endsWith('/csrf')) {
        await new Promise(resolve => setTimeout(resolve, 17000))
        return response({ token: 'csrf' })
      }
      return response(null, 204)
    })
    vi.stubGlobal('fetch', request)
    render(<AccountSecurity privateBeta signedIn={false} onSessionEnded={vi.fn()} />)
    fireEvent.change(screen.getByLabelText('Email para recuperar o verificar'), { target: { value: 'ana@example.test' } })
    fireEvent.click(screen.getByText('Solicitar verificación'))
    await act(() => vi.advanceTimersByTimeAsync(16000))
    expect(timeout).toHaveBeenCalledWith(60000)
    expect(screen.getByRole('status')).toHaveTextContent('Estamos iniciando el servidor')
    expect(screen.getByText('Solicitar verificación')).toBeDisabled()
    await act(() => vi.advanceTimersByTimeAsync(1000))
    expect(screen.getByRole('status')).toHaveTextContent('Si tu email está invitado')
    expect(request.mock.calls.map(([url]) => url)).toEqual(['/api/auth/csrf', '/api/auth/confirmation'])
  } finally {
    timeout.mockRestore()
    vi.useRealTimers()
  }
})
