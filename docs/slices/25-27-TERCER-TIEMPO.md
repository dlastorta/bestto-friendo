# Tercer tiempo — Slices 25 a 27

El organizador propietario gestiona las cuentas desde Tercer tiempo. Al deshabilitar el módulo se mantiene la lectura privada. No hay movimientos bancarios ni cambios en Finanzas o en la competición.

## 25 · Compras

Ingresá concepto, importe positivo con hasta dos decimales y quién pagó, incluso si no asistió. Se admite hasta 999999999999,99 por operación. El código de tres letras de la primera compra fija la moneda del evento aun si se anula. Para corregir, anulá con motivo y registrá la operación correcta.

## 26 · Reparto

Cada compra general se reparte entre los presentes incluidos. Se asigna la misma cantidad de centavos enteros y los sobrantes de a uno por orden de alta. Con cero participantes queda pendiente de reparto y se suspenden sugerencias y nuevas transferencias. El pagador conserva el crédito.

Saldo = compras pagadas − parte asignada + transferencias enviadas − transferencias recibidas. Un valor positivo indica cuánto cobrar. Las sugerencias cruzan deudas y créditos de mayor a menor hasta saldar todos los importes.

## 27 · Grupos y liquidación

La asistencia y las exclusiones generales recalculan todas las compras generales. Un grupo fijo identifica invitados concretos y permanece igual aunque cambien asistencia o exclusiones. Se puede elegir a un pagador externo al grupo entre los invitados. Nombres iguales se distinguen por número de alta.

Registrá transferencias reales, incluso parciales, de un deudor a un acreedor hasta el menor de ambos saldos. Las correcciones y anulaciones conservan transferencias previas y pueden generar saldos nuevos. Solo se anulan compras o transferencias vigentes, con motivo. El historial conserva actor, fecha y versiones.

## API y verificación

GET del evento incluye `accounts` con movimientos, saldos, monto pendiente y sugerencias. POST bajo `/api/tournaments/{id}/third-time` con CSRF y `expectedVersion`:

- `purchases` recibe payer, detail, amount, currency y participants (null para reparto general o IDs únicos).
- `exclusions` recibe guestId y excluded.
- `transfers` recibe from, to y amount.
- `voids` recibe entryId y reason.

Probar con Ana y Beto presentes y Carla ausente. Si Carla paga 10,01 se le deben 5,01 y 5,00 respectivamente. Registrar 2 de Beto a Carla, comprobar que restan 3 de Beto, anular la transferencia y verificar la restitución. Excluir a Ana y confirmar que Beto debe 10,01. Una compra de grupo fijo debe ignorar esos cambios.

Aplicar la migración después de PlayerWithdrawals en cada base antes del despliegue. Ver [script para revisión manual](../../scripts/neon-slice27.sql).
