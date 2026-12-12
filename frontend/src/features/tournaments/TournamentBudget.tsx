import { useEffect, useState } from 'react'

export type Budget = { revision: number; currency: string; lines: { category: string; amount: number }[];
  estimatedPaidEntries: number; reservePercent: number; total: number; suggestedEntryFee: number | null;
  reason: string; actorPlayerId: string; at: string; previousEntryFee: number | null; appliedEntryFee: number | null }
type Props = { currency: string; entryFee: number; enabled: boolean; busy: boolean; hasMovements: boolean;
  budget: Budget | null; history: Budget[]; onSave: (body: object) => Promise<void>; onApply: (revision: number) => Promise<void> }

export function TournamentBudget({ currency, entryFee, enabled, busy, hasMovements, budget, history, onSave, onApply }: Props) {
  const [lines, setLines] = useState([{ category: '', amount: '0' }])
  const [estimated, setEstimated] = useState('0')
  const [reserve, setReserve] = useState('0')
  const [reason, setReason] = useState('')
  const [confirm, setConfirm] = useState(false)
  useEffect(() => {
    setLines(budget?.lines.map(l => ({ category: l.category, amount: String(l.amount) })) ?? [{ category: '', amount: '0' }])
    setEstimated(String(budget?.estimatedPaidEntries ?? 0)); setReserve(String(budget?.reservePercent ?? 0))
    setReason(''); setConfirm(false)
  }, [budget, currency])
  const money = (value: number, code = currency) => `${value.toFixed(2)} ${code}`
  return <section aria-label="Presupuesto del torneo">
    <h4>Presupuesto y precio sugerido</h4>
    <p>La planificación no registra pagos ni gastos. El precio solo cambia al aplicarlo explícitamente.</p>
    {budget ? <>
      <p>Presupuesto guardado: {money(budget.total)} · Reserva: {budget.reservePercent}% · Inscripciones pagas estimadas: {budget.estimatedPaidEntries}</p>
      <p>{budget.suggestedEntryFee === null ? 'Sin precio sugerido: la estimación de inscripciones pagas es cero.' : `Precio sugerido: ${money(budget.suggestedEntryFee)}`}</p>
    </> : <p>No hay presupuesto guardado para la moneda actual.</p>}
    <p>Precio de inscripción actual: {money(entryFee)}</p>
    {hasMovements && <p>El precio está fijo porque ya se registraron movimientos. Podés revisar el presupuesto sin modificarlo.</p>}
    {enabled && <form className="game-form" onSubmit={event => {
      event.preventDefault()
      void onSave({ lines: lines.map(l => ({ category: l.category, amount: Number(l.amount) })), estimatedPaidEntries: Number(estimated), reservePercent: Number(reserve), reason })
    }}>
      <fieldset disabled={busy}><legend>Estimación de gastos en {currency}</legend>
        {lines.map((line, index) => <div key={index}>
          <label>Categoría presupuestada {index + 1}<input required maxLength={80} value={line.category} onChange={e => setLines(values => values.map((v, i) => i === index ? { ...v, category: e.target.value } : v))} /></label>
          <label>Importe presupuestado {index + 1}<input required type="number" min="0" max="1000000000" step="0.01" value={line.amount} onChange={e => setLines(values => values.map((v, i) => i === index ? { ...v, amount: e.target.value } : v))} /></label>
          <button type="button" disabled={lines.length === 1} onClick={() => setLines(values => values.filter((_, i) => i !== index))}>Quitar categoría {index + 1}</button>
        </div>)}
        <button type="button" disabled={lines.length >= 100} onClick={() => setLines(values => [...values, { category: '', amount: '0' }])}>Agregar categoría presupuestada</button>
        <label>Inscripciones pagas estimadas<input required type="number" min="0" max="1000000" step="1" value={estimated} onChange={e => setEstimated(e.target.value)} /></label>
        <label>Reserva porcentual<input required type="number" min="0" max="100" step="0.01" value={reserve} onChange={e => setReserve(e.target.value)} /></label>
        <label>Motivo del cambio de presupuesto<input required={history.length > 0} maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>
        <button>Guardar presupuesto</button>
      </fieldset>
    </form>}
    {enabled && !hasMovements && budget?.suggestedEntryFee != null && <>
      <button disabled={busy} onClick={() => setConfirm(true)}>Aplicar precio sugerido</button>
      {confirm && <div role="group" aria-label="Confirmar aplicación del precio">
        <p>El precio pasará de {money(entryFee)} a {money(budget.suggestedEntryFee)} usando la revisión guardada {budget.revision}.</p>
        <button disabled={busy} onClick={() => void onApply(budget.revision)}>Confirmar precio de inscripción</button>
        <button disabled={busy} onClick={() => setConfirm(false)}>Cancelar aplicación</button>
      </div>}
    </>}
    {history.length > 0 && <details><summary>Historial de presupuestos</summary>
      {history.map(revision => <article key={revision.revision}>
        <h5>Revisión {revision.revision}</h5>
        <p>{new Date(revision.at).toLocaleString()} · actor {revision.actorPlayerId} · {revision.reason || 'Presupuesto inicial'}</p>
        <ul>{revision.lines.map(line => <li key={line.category}>{line.category}: {money(line.amount, revision.currency)}</li>)}</ul>
        <p>Total: {money(revision.total, revision.currency)} · Reserva: {revision.reservePercent}% · Estimación: {revision.estimatedPaidEntries}</p>
        {revision.appliedEntryFee !== null && <p>Precio aplicado: {money(revision.appliedEntryFee, revision.currency)} (anterior: {money(revision.previousEntryFee ?? 0, revision.currency)}).</p>}
      </article>)}
    </details>}
  </section>
}
