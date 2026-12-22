import { createHash } from 'node:crypto'
import { mkdirSync } from 'node:fs'
import { homedir } from 'node:os'
import { join } from 'node:path'
import { DatabaseSync } from 'node:sqlite'
import { setTimeout as delay } from 'node:timers/promises'

export const subject = 'Invitación a la beta de Bestto Friendo'
const message = `¡Hola!

Te invito a probar Bestto Friendo, una aplicación para organizar torneos de cartas. Podés crear torneos, inscribir jugadores y cargar resultados.

Para entrar por primera vez usá la dirección en la que recibiste esta invitación, tal como figura en el campo Para.

1. Abrí https://besttofriendo.com/#perfil y buscá «Acceso y recuperación» en Mi cuenta.
2. Escribí tu email en «Email para recuperar o verificar» y elegí «Solicitar verificación».
3. Abrí el enlace del correo dentro de una hora. Elegí una contraseña de 12 a 128 caracteres y pulsá «Verificar email y crear contraseña».
4. Iniciá sesión con tu email y tu nueva contraseña.

Si ya tenés contraseña, podés iniciar sesión directamente. Si ya verificaste tu email y te falta la clave, elegí «Recuperar contraseña». Si algún correo tarda, revisá la carpeta de spam.

¡Gracias por probar la beta!
Diego`

export function addresses(value) {
  const list = value.split(',').map(s => s.trim().toLowerCase())
  if (!list.every(s => /^[a-z0-9_+%-]+(?:\.[a-z0-9_+%-]+)*@[a-z0-9-]+(?:\.[a-z0-9-]+)+$/.test(s) && s.length <= 254))
    throw Error('Revisá las direcciones antes de enviar.')
  return [...new Set(list)]
}

export async function invite(db, email, key, send = fetch) {
  db.exec('CREATE TABLE IF NOT EXISTS welcome (digest TEXT PRIMARY KEY, status TEXT NOT NULL, created TEXT DEFAULT CURRENT_TIMESTAMP, provider_id TEXT)')
  const digest = createHash('sha256').update('besttofriendo-welcome/' + email).digest('hex')
  const claim = db.prepare("INSERT OR IGNORE INTO welcome(digest,status) VALUES (?, 'pending')").run(digest)
  if (!claim.changes)
    return db.prepare('SELECT status FROM welcome WHERE digest=?').get(digest).status === 'sent' ? 'omitido' : 'revisar'

  // Una respuesta perdida puede significar que el proveedor ya lo aceptó.
  try {
    const response = await send('https://api.resend.com/emails', {
      method: 'POST', redirect: 'error', signal: AbortSignal.timeout(20000),
      headers: {
        Authorization: 'Bearer ' + key, 'Content-Type': 'application/json',
        'Idempotency-Key': 'beta-welcome/' + digest
      },
      body: JSON.stringify({
        from: 'Bestto Friendo <noreply@besttofriendo.com>',
        to: [email], subject, text: message
      })
    })
    if (!response.ok) return 'revisar HTTP ' + response.status
    const { id } = await response.json()
    if (typeof id !== 'string' || !id) return 'revisar'
    db.prepare("UPDATE welcome SET status='sent', provider_id=? WHERE digest=?").run(id, digest)
    return 'aceptado'
  } catch {
    return 'revisar'
  }
}

if (import.meta.main) {
  const list = addresses(process.env.Deployment__InvitedOrganizers ?? '')
  const selected = addresses(process.env.BETA_RECIPIENTS ?? '')
  if (!selected.every(e => list.includes(e))) throw Error('Hay destinatarios fuera de la lista habilitada.')
  const dir = join(homedir(), '.bestto-friendo')
  mkdirSync(dir, { recursive: true, mode: 0o700 })
  const db = new DatabaseSync(join(dir, 'welcome.sqlite'))
  const key = process.env.RESEND_API_KEY?.trim()
  if (process.argv[2] !== '--send' || !key) {
    console.log('Simulación. Destinatarios habilitados:', selected.length)
    process.exitCode = process.argv[2] === '--send' ? 1 : 0
  } else {
    for (const [i, email] of selected.entries()) {
      const result = await invite(db, email, key)
      console.log(i + 1, result)
      if (result.startsWith('revisar')) {
        process.exitCode = 1
        break
      }
      if (result === 'aceptado') await delay(1100)
    }
  }
  db.close()
}
