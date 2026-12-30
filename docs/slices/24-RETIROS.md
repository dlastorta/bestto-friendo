# Slice 24 — Retiros por ronda

## Operación

- En Rondas → Retiros, seleccionar un inscripto activo y confirmar. El motivo
  inicial es opcional. Para deshacer, elegir al retirado de la ronda actual y
  completar el motivo. Historial conserva jugador, ronda, acción, actor y fecha.
- Para retirar a uno o ambos jugadores junto al último resultado, activar «Resultado con retiro» antes de elegir el resultado y marcarlos
  en el diálogo de confirmación. Cancelar descarta la selección. El forfeit
  por sí solo no retira a nadie.
- La tabla privada y la publicada mantienen el puesto y muestran «Retirado en
  ronda N». El motivo es privado. Ver [reglas](../TOURNAMENT_RULES.md).

## Contratos

El grupo de rondas requiere organizador propietario y CSRF para escribir.
GET /api/tournaments/{id}/rounds incluye activeCount, matchesVersion,
withdrawalRounds (ronda de retiro vigente por jugador) y withdrawals.
POST /api/tournaments/{id}/rounds/withdrawals recibe playerId, round, undo,
reason y expectedMatchesVersion. Devuelve 204 al guardar. Para retirar al
cargar un resultado, enviar withdrawPlayerIds y expectedMatchesVersion junto
al resultado. Ante conflicto recargar antes de reintentar.

## Despliegue y prueba

La tabla requiere [revisión manual de Neon](../NEON_MIGRATIONS.md) antes de
desplegar la API. Sin retiros, los torneos existentes conservan el padrón completo.

1. Con tres jugadores y dos rondas, generar la primera y retirar al jugador
   con bye. Comprobar que conserva el bye y deshacer con motivo.
2. Confirmar el resultado retirando a un contendiente. Comprobar que la nueva
   ronda enfrenta a los dos activos, sin bye, y que la tabla conserva al tercero.
3. Revisar Historial, intentar deshacer el retiro de una ronda anterior y
   verificar que Finanzas conserva saldos y movimientos. Completar y cerrar.
4. Con ocho jugadores, retirar a uno y verificar que el Top queda bloqueado.
   Con menos de dos activos, comprobar la opción de cierre tras guardar resultados.
