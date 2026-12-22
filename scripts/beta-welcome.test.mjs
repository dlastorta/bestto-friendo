import { test } from 'node:test'
import assert from 'node:assert/strict'
import { DatabaseSync } from 'node:sqlite'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { addresses, invite } from './beta-welcome.mjs'

test('otra ejecución omite la bienvenida aceptada aunque cambie la clave', async t => {
  const dir = mkdtempSync(join(tmpdir(), 'welcome-'))
  t.after(() => rmSync(dir, { recursive: true }))
  const path = join(dir, 'test.sqlite')
  const first = new DatabaseSync(path)
  const email = 'a@test.invalid'
  assert.equal(await invite(first, email, 'test', async () => Response.json({ id: 'abc' })), 'aceptado')
  first.close()
  const second = new DatabaseSync(path)
  assert.equal(await invite(second, email, 'other', async () => assert.fail()), 'omitido')
  second.close()
})

test('normaliza y valida el lote antes del primer envío', () => {
  assert.deepEqual(addresses(' A@test.invalid, a@test.invalid '), ['a@test.invalid'])
  assert.throws(() => addresses('a@test.invalid,mal'))
})

test('un solo destinatario, origen fijo y reserva antes de enviar en paralelo', async () => {
  const db = new DatabaseSync(':memory:')
  const requests = []
  const send = async (url, options) => {
    requests.push(options)
    return Response.json({ id: 'ok' })
  }
  const run = () => invite(db, 'a@test.invalid', 'test', send)
  assert.deepEqual(await Promise.all([run(), run()]), ['aceptado', 'revisar'])
  assert.equal(await run(), 'omitido')
  assert.equal(requests.length, 1)
  const body = JSON.parse(requests[0].body)
  assert.deepEqual(body.to, ['a@test.invalid'])
  assert.equal(body.from, 'Bestto Friendo <noreply@besttofriendo.com>')
  assert.match(body.text, /Solicitar verificación/)
  assert.match(body.text, /Verificar email y crear contraseña/)
  assert.doesNotMatch(body.text, /segundo correo/)
  assert.match(body.text, /Recuperar contraseña/)
  assert.equal(requests[0].redirect, 'error')
  assert.ok(requests[0].headers['Idempotency-Key'])
  db.close()
})

test('un error de red o respuesta incompleta no permite un segundo envío', async () => {
  for (const failure of [() => { throw Error() }, () => Response.json({}), () => new Response(null, {status: 429})]) {
    const db = new DatabaseSync(':memory:')
    let calls = 0
    const run = () => invite(db, 'b@test.invalid', 'test', async () => { calls++; return failure() })
    assert.match(await run(), /^revisar/)
    assert.equal(await run(), 'revisar')
    assert.equal(calls, 1)
    db.close()
  }
})
