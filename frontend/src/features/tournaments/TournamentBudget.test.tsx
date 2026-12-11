import { afterEach, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { TournamentBudget, type Budget } from './TournamentBudget'
import { TournamentFinance } from './TournamentFinance'

afterEach(() => vi.unstubAllGlobals())
const budget: Budget = { revision: 1, currency: 'ARS', lines: [{ category: 'Local', amount: 100 }],
  estimatedPaidEntries: 3, reservePercent: 10, total: 100, suggestedEntryFee: 36.67, reason: '',
  actorPlayerId: 'owner', at: '2026-12-11T12:00:00Z', previousEntryFee: null, appliedEntryFee: null }
const response = (body: unknown) => ({ ok: true, status: 200, json: async () => body })

it('requiere confirmación explícita para aplicar la revisión guardada', async () => {
  const apply = vi.fn(async () => {})
  render(<TournamentBudget currency="ARS" entryFee={100} enabled busy={false} hasMovements={false}
    budget={budget} history={[budget]} onApply={apply} onSave={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Aplicar precio sugerido' }))
  expect(apply).not.toHaveBeenCalled()
  expect(screen.getByText(/El precio pasará de 100.00 ARS a 36.67 ARS/)).toBeInTheDocument()
  fireEvent.click(screen.getByRole('button', { name: 'Confirmar precio de inscripción' }))
  await waitFor(() => expect(apply).toHaveBeenCalledWith(1))
})

it.each([
  { enabled: false, hasMovements: false, suggestedEntryFee: 36.67 },
  { enabled: true, hasMovements: true, suggestedEntryFee: 36.67 },
  { enabled: true, hasMovements: false, suggestedEntryFee: null },
])('no permite aplicar un precio en un estado no elegible: %j', props => {
  render(<TournamentBudget currency="ARS" entryFee={100} busy={false} {...props}
    budget={{ ...budget, suggestedEntryFee: props.suggestedEntryFee }} history={[budget]} onApply={vi.fn()} onSave={vi.fn()} />)
  expect(screen.queryByRole('button', { name: 'Aplicar precio sugerido' })).not.toBeInTheDocument()
  expect(screen.getByText('Historial de presupuestos')).toBeInTheDocument()
  if (!props.enabled) expect(screen.queryByRole('button', { name: 'Guardar presupuesto' })).not.toBeInTheDocument()
  if (props.suggestedEntryFee === null) expect(screen.getByText(/Sin precio sugerido/)).toBeInTheDocument()
})

it('guarda sin cambiar precio y aplica por API con CSRF y versiones del servidor', async () => {
  let view = { enabled: true, currency: 'ARS', entryFee: 100, version: 1, income: 0, expenses: 0, cashBalance: 0,
    participants: [], entries: [], budget: null as Budget | null, budgetHistory: [] as Budget[] }
  const requests = vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/auth/csrf') return response({ token: 'csrf' })
    if (url.endsWith('/budget') && options?.method === 'PUT') view = { ...view, budget, budgetHistory: [budget], version: 2 }
    if (url.endsWith('/budget/apply-price')) {
      const applied = { ...budget, revision: 2, appliedEntryFee: 36.67, previousEntryFee: 100 }
      view = { ...view, budget: applied, budgetHistory: [applied, budget], entryFee: 36.67, version: 3 }
    }
    return response(view)
  })
  vi.stubGlobal('fetch', requests)
  render(<TournamentFinance tournamentId="tournament" onAccessLost={vi.fn()} />)
  fireEvent.click(screen.getByRole('button', { name: 'Consultar finanzas' }))
  await screen.findByRole('button', { name: 'Guardar presupuesto' })
  fireEvent.change(screen.getByLabelText('Categoría presupuestada 1'), { target: { value: 'Local' } })
  fireEvent.change(screen.getByLabelText('Importe presupuestado 1'), { target: { value: '100' } })
  fireEvent.change(screen.getByLabelText('Inscripciones pagas estimadas'), { target: { value: '3' } })
  fireEvent.change(screen.getByLabelText('Reserva porcentual'), { target: { value: '10' } })
  fireEvent.click(screen.getByRole('button', { name: 'Guardar presupuesto' }))
  await screen.findByText('Precio sugerido: 36.67 ARS')
  expect(screen.getByLabelText('Precio de inscripción')).toHaveValue(100)
  expect(requests).toHaveBeenCalledWith('/api/tournaments/tournament/finance/budget', expect.objectContaining({
    method: 'PUT', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }),
    body: JSON.stringify({ lines: [{ category: 'Local', amount: 100 }], estimatedPaidEntries: 3, reservePercent: 10, reason: '', expectedVersion: 1 }),
  }))
  fireEvent.click(screen.getByRole('button', { name: 'Aplicar precio sugerido' }))
  fireEvent.click(screen.getByRole('button', { name: 'Confirmar precio de inscripción' }))
  await waitFor(() => expect(screen.getByLabelText('Precio de inscripción')).toHaveValue(36.67))
  expect(requests).toHaveBeenCalledWith('/api/tournaments/tournament/finance/budget/apply-price', expect.objectContaining({
    method: 'POST', headers: expect.objectContaining({ 'X-CSRF-TOKEN': 'csrf' }),
    body: JSON.stringify({ expectedBudgetRevision: 1, expectedVersion: 2 }),
  }))
})
