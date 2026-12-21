import { useEffect, useRef, useState } from 'react'

export function QuickResult({ one, two, stage, draw = false, submit }: {
  one: string; two: string; stage: string; draw?: boolean
  submit: (outcome: string, kind: string) => void
}) {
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
    trigger.current = button
    setChoice(outcome)
  }
  function clear() {
    dialog.current?.close?.()
    setChoice('')
    trigger.current?.focus()
  }
  const first = choice === 'PlayerOneWin'
  const question = choice === 'Draw' ? `¿Confirmás el empate entre ${one} y ${two} en ${stage}?`
    : `¿Confirmás que ${first ? one : two} le ganó a ${first ? two : one}${forfeit ? ' por forfeit' : ''} en ${stage}?`
  return <div className="quick-result">
    {['PlayerOneWin', 'PlayerTwoWin'].map((value, i) =>
      <label key={value}><input type="checkbox" checked={choice === value}
        onChange={e => pick(value, e.currentTarget)} />Gana {i ? two : one}</label>)}
    {draw && <button type="button" disabled={forfeit} onClick={e => pick('Draw', e.currentTarget)}>Empate</button>}
    <label><input type="checkbox" checked={forfeit} onChange={e => setForfeit(e.target.checked)} />Forfeit</label>
    {choice && <dialog ref={dialog} aria-label={question} onCancel={e => { e.preventDefault(); clear() }}>
      <p>{question}</p>
      <button type="button" onClick={() => { clear(); submit(choice, forfeit ? 'Forfeit' : 'Played') }}>Confirmar</button>
      <button type="button" onClick={clear}>Cancelar</button>
    </dialog>}
  </div>
}
