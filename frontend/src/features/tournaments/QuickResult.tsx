import { useEffect, useRef, useState } from 'react'

export function QuickResult({ one, two, stage, draw = false, eligible = [], instant = false, submit }: {
  one: string; two: string; stage: string; draw?: boolean
  instant?: boolean
  eligible?: { id: string; name: string }[]
  submit: (outcome: string, kind: string, withdrawals: string[]) => void
}) {
  const [withdrawals, setWithdrawals] = useState<string[]>([])
  const [withDrop, setWithDrop] = useState(false)
  const [choice, setChoice] = useState('')
  const [forfeit, setForfeit] = useState(false)
  const dialog = useRef<HTMLDialogElement>(null)
  const trigger = useRef<HTMLElement | null>(null)
  useEffect(() => {
    if (!choice || !dialog.current) return
    if (dialog.current.showModal) dialog.current.showModal()
    else dialog.current.setAttribute('open', '')
  }, [choice])
  function pick(outcome: string, button: HTMLElement) {
    if (instant && !withDrop) {
      submit(outcome, forfeit ? 'Forfeit' : 'Played', [])
      return
    }
    trigger.current = button
    setChoice(outcome)
  }
  function clear() {
    dialog.current?.close?.()
    setChoice(''); setWithdrawals([]); setWithDrop(false)
    trigger.current?.focus()
  }
  const first = choice === 'PlayerOneWin'
  const question = choice === 'Draw' ? `¿Confirmás el empate entre ${one} y ${two} en ${stage}?`
    : `¿Confirmás que ${first ? one : two} le ganó a ${first ? two : one}${forfeit ? ' por forfeit' : ''} en ${stage}?`
  return <div className="quick-result">
    {['PlayerOneWin', 'PlayerTwoWin'].map((value, i) =>
      <button type="button" key={value} aria-label={'Gana ' + (i ? two : one)}
        onClick={e => pick(value, e.currentTarget)}>Gana {i ? two : one}</button>)}
    {draw && <button type="button" disabled={forfeit} onClick={e => pick('Draw', e.currentTarget)}>Empate</button>}
    <label><input type="checkbox" checked={forfeit} onChange={e => setForfeit(e.target.checked)} />Forfeit</label>
    {eligible.length > 0 && <label className="drop-toggle"><input type="checkbox" checked={withDrop}
      onChange={e => setWithDrop(e.target.checked)} />Resultado con retiro</label>}
    {choice && <dialog ref={dialog} aria-label={question} onCancel={e => { e.preventDefault(); clear() }}>
      <p>{question}</p>
      {eligible.length > 0 && <fieldset className="withdraw-options">
        <legend>¿Alguien se retira después de esta ronda?</legend>
        {eligible.map(p => <label key={p.id}><input type="checkbox" checked={withdrawals.includes(p.id)}
          onChange={e => setWithdrawals(e.target.checked ? [...withdrawals, p.id] : withdrawals.filter(id => id !== p.id))} />
          Retirar a {p.name}</label>)}
        {withdrawals.length > 0 && <small>Conserva el resultado y queda fuera de los próximos cruces y del Top 8.</small>}
      </fieldset>}
      <button type="button" disabled={withDrop && !withdrawals.length} onClick={() => { clear(); submit(choice, forfeit ? 'Forfeit' : 'Played', withdrawals) }}>Confirmar</button>
      <button type="button" onClick={clear}>Cancelar</button>
    </dialog>}
  </div>
}
