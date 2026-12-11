import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ExpenseReceipts, type Receipt } from './ExpenseReceipts'
import { TournamentFinance } from './TournamentFinance'

const receipt: Receipt = { id: 'r1', revision: 1, fileName: 'ticket.pdf', size: 100, reason: '', actorPlayerId: 'owner', at: '2026-12-11T10:00:00Z' }
afterEach(() => vi.unstubAllGlobals())
describe('ExpenseReceipts', () => {
  it('keeps history readable without offering writes when disabled or voided', () => {
    const download = vi.fn().mockResolvedValue(undefined)
    render(<ExpenseReceipts description="Local" receipts={[{ ...receipt, id: 'r2', revision: 2, reason: 'Más legible' }, receipt]}
      writable={false} busy={false} onUpload={vi.fn()} onDownload={download} />)
    expect(screen.queryByLabelText('Archivo del comprobante')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Descargar ticket.pdf (rev. 1)' }))
    expect(download).toHaveBeenCalledWith(receipt)
    expect(screen.getByText('Motivo: Más legible')).toBeInTheDocument()
  })
  it('requires a reason for replacement and rejects oversized files before upload', async () => {
    const upload = vi.fn()
    render(<ExpenseReceipts description="Local" receipts={[receipt]} writable busy={false} onUpload={upload} onDownload={vi.fn()} />)
    expect(screen.getByLabelText('Motivo del comprobante')).toBeRequired()
    fireEvent.change(screen.getByLabelText('Archivo del comprobante'), { target: { files: [new File([new Uint8Array(5 * 1024 * 1024 + 1)], 'x.pdf', { type: 'application/pdf' })] } })
    fireEvent.change(screen.getByLabelText('Motivo del comprobante'), { target: { value: 'Reemplazo' } })
    // jsdom does not update the native file-input validity when files are supplied by fireEvent.
    fireEvent.submit(screen.getByRole('button', { name: 'Reemplazar comprobante' }).closest('form')!)
    expect(await screen.findByRole('alert')).toHaveTextContent('hasta 5 MB')
    expect(upload).not.toHaveBeenCalled()
  })
  it('uploads raw bytes with CSRF and the observed ledger version, then shows history', async () => {
    const view = { enabled: true, currency: 'ARS', entryFee: 100, version: 2, income: 0, expenses: 25, cashBalance: -25,
      participants: [], budget: null, budgetHistory: [], entries: [{ id: 'expense', kind: 'Expense', amount: 25, category: 'Local', description: 'Alquiler', at: receipt.at, actorPlayerId: 'owner', voidedAt: null, voidReason: null, receipts: [] as Receipt[] }] }
    const fetcher = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify(view)))
      .mockResolvedValueOnce(new Response(JSON.stringify({ token: 'csrf' })))
      .mockResolvedValueOnce(new Response(JSON.stringify({ ...view, version: 3, entries: [{ ...view.entries[0], receipts: [receipt] }] })))
    vi.stubGlobal('fetch', fetcher)
    render(<TournamentFinance tournamentId="tournament" onAccessLost={vi.fn()} />)
    fireEvent.click(screen.getByRole('button', { name: 'Consultar finanzas' }))
    const input = await screen.findByLabelText('Archivo del comprobante')
    const file = new File(['%PDF-1.7'], 'ticket.pdf', { type: 'application/pdf' })
    fireEvent.change(input, { target: { files: [file] } })
    fireEvent.submit(screen.getByRole('button', { name: 'Adjuntar comprobante' }).closest('form')!)
    await screen.findByRole('button', { name: 'Descargar ticket.pdf (rev. 1)' })
    expect(fetcher).toHaveBeenLastCalledWith('/api/tournaments/tournament/finance/entries/expense/receipts', expect.objectContaining({
      method: 'POST', body: file, headers: expect.objectContaining({ 'Content-Type': 'application/pdf', 'X-CSRF-TOKEN': 'csrf', 'X-Finance-Version': '2', 'X-Receipt-Name': 'ticket.pdf' }),
    }))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Reemplazar comprobante' })).toBeDisabled())
    expect(screen.getByText(/Saldo de caja: -25.00 ARS/)).toBeInTheDocument()
  })
})
