import { expect, it, vi } from 'vitest'
import { redirectLegacySite } from './legacyRedirect'

it.each([
  '/',
  '/#perfil',
  '/torneo?ref=a%2Fb#torneos/123/rondas',
  '/#account-confirm?email=ana%40example.test&token=test%2Bvalue',
  '/#account-reset?email=ana%40example.test&token=test',
  '//example.test/path',
])('reemplaza la dirección anterior sin perder %s', path => {
  const replace = vi.fn()
  expect(redirectLegacySite({ href: 'https://bestto-friendo.pages.dev' + path, replace })).toBe(true)
  expect(replace).toHaveBeenCalledExactlyOnceWith('https://besttofriendo.com' + path)
})

it.each([
  'https://besttofriendo.com/#perfil',
  'https://preview.bestto-friendo.pages.dev/',
  'https://bestto-friendo.pages.dev.example.test/',
  'http://localhost:5173/',
  'https://bestto-friendo.pages.dev/api',
  'https://bestto-friendo.pages.dev/api/auth/confirmation',
])('mantiene el origen de %s', href => {
  const replace = vi.fn()
  expect(redirectLegacySite({ href, replace })).toBe(false)
  expect(replace).not.toHaveBeenCalled()
})
