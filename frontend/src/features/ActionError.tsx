import { useEffect, useRef } from 'react'

export function ActionError({ message }: { message: string }) {
  const alert = useRef<HTMLParagraphElement>(null)
  useEffect(() => { alert.current?.focus() }, [message])
  return <p className="form-alert form-alert--error" role="alert" tabIndex={-1} ref={alert}>{message}</p>
}
