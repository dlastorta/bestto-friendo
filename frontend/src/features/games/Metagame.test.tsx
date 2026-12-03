import { fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { Metagame } from './Metagame'
import { ClassificationFields, TaxonomyAdmin } from './Taxonomy'

afterEach(() => vi.unstubAllGlobals())
const game = { id: 'game', name: 'Juego Azul' }
const taxonomy = { formats: [{ id: 'standard', name: 'Estándar' }], archetypes: [
  { id: 'control', name: 'Control', formatId: 'standard' }, { id: 'aggro', name: 'Agresivo', formatId: null },
] }
const reply = (data: unknown, status = 200) => ({ ok: status < 400, status, json: async () => data })

it('muestra cobertura, resultados y puntos históricos; recargar elimina datos retirados', async () => {
  let published = true
  const fetcher = vi.fn(async (url: string) => {
    if (url === '/api/games') return reply([game])
    if (url.endsWith('/taxonomy')) return reply(taxonomy)
    return reply({ tournaments: published ? [{ id: 'cup', name: 'Copa', totalRegistrations: 3, authorizedRegistrations: 1, excludedRegistrations: 2,
      winPoints: 9, drawPoints: 4, lossPoints: 2, formats: [{ formatId: 'standard', name: 'Estándar', registrations: 1,
        archetypes: [{ archetypeId: 'control', name: 'Control', registrations: 1, popularity: 100, wins: 0, draws: 1, losses: 0, played: 1, points: 4 }] }] }] : [] })
  })
  vi.stubGlobal('fetch', fetcher)
  render(<Metagame />)
  await screen.findByRole('option', { name: 'Juego Azul' })
  fireEvent.change(screen.getByLabelText('Juego del metajuego'), { target: { value: 'game' } })
  fireEvent.click(screen.getByRole('button', { name: 'Consultar metajuego' }))
  expect(await screen.findByText(/1 de 3 inscripciones autorizadas; 2 excluidas/)).toBeInTheDocument()
  expect(screen.getByRole('meter', { name: 'Popularidad de Control' })).toHaveAttribute('value', '100')
  expect(within(screen.getByRole('row', { name: /Control/ })).getByText('4')).toBeInTheDocument()
  expect(fetcher).toHaveBeenCalledWith('/api/public/metagame?gameId=game', expect.objectContaining({ credentials: 'omit', cache: 'no-store' }))
  published = false
  fireEvent.click(screen.getByRole('button', { name: 'Consultar metajuego' }))
  expect(await screen.findByText('No hay torneos publicados para esta consulta.')).toBeInTheDocument()
  expect(screen.queryByRole('row', { name: /Control/ })).not.toBeInTheDocument()
})

it('filtra arquetipos por formato y conserva los de ámbito del juego', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => reply(taxonomy)))
  const changed = vi.fn()
  const { rerender } = render(<ClassificationFields gameId="game" formatId="" archetypeId="" onChange={changed} />)
  await screen.findByRole('option', { name: 'Agresivo' })
  expect(screen.queryByRole('option', { name: 'Control' })).not.toBeInTheDocument()
  fireEvent.change(screen.getByLabelText('Formato del mazo'), { target: { value: 'standard' } })
  expect(changed).toHaveBeenCalledWith('standard', '')
  rerender(<ClassificationFields gameId="game" formatId="standard" archetypeId="" onChange={changed} />)
  expect(screen.getByRole('option', { name: 'Control' })).toBeInTheDocument()
})

it('crea taxonomía con CSRF y comunica pérdida del permiso administrativo', async () => {
  const lost = vi.fn()
  const fetcher = vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/games') return reply([game])
    if (url === '/api/auth/csrf') return reply({ token: 'csrf' })
    if (options?.method === 'POST') return reply({}, 403)
    return reply(taxonomy)
  })
  vi.stubGlobal('fetch', fetcher)
  render(<TaxonomyAdmin onAccessLost={lost} />)
  await screen.findByRole('option', { name: 'Juego Azul' })
  fireEvent.change(screen.getByLabelText('Juego de la clasificación'), { target: { value: 'game' } })
  fireEvent.change(screen.getByLabelText('Nombre de clasificación'), { target: { value: 'Moderno' } })
  fireEvent.click(screen.getByRole('button', { name: 'Crear clasificación' }))
  await vi.waitFor(() => expect(lost).toHaveBeenCalledOnce())
  expect(fetcher).toHaveBeenCalledWith('/api/games/game/taxonomy/formats', expect.objectContaining({ headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }) }))
})
