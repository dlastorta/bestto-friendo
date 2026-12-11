# Slice 20 — Presupuestos y precio sugerido

Confirmado el 2026-12-11: presupuesto por categoría, cantidad estimada de
inscripciones pagas y reserva porcentual, dentro del módulo Finanzas y solo para
el organizador propietario con rol vigente.

Precio sugerido = techo a dos decimales de
`total presupuestado × (1 + reserva / 100) / inscripciones pagas estimadas`.
Con cero inscripciones estimadas no hay precio sugerido. La estimación es manual,
independiente del número de inscriptos, pagos y exenciones reales.

Guardar un presupuesto no cambia el precio ni registra movimientos. Aplicar el
precio sugerido es una acción explícita, permitida exclusivamente antes del primer
movimiento (incluidos los anulados). Presupuestos siguen siendo revisables después,
sin modificar el precio congelado, deudas, caja ni resultados deportivos.

Cada guardado/aplicación conserva revisión, actor, fecha y moneda; los cambios de
presupuesto requieren motivo desde la segunda revisión. Aplicar conserva precio
anterior y nuevo. Una moneda distinta deja el presupuesto anterior solo en historia;
no convertir importes automáticamente. Usar la moneda del ledger actual.

Límites técnicos: 1–100 categorías distintas (1–80 caracteres), importes no negativos
con dos decimales y total hasta 1.000.000.000; reserva 0–100% con dos decimales;
estimación de 0–1.000.000 inscripciones. El precio aplicado conserva el límite
monetario del Slice 19. Versiones esperadas evitan sobrescrituras y carreras con pagos.

Aceptación: dominio puro, API/React, migración aditiva, privacidad entre clientes,
propiedad/CSRF/rol vigente, módulo deshabilitado en solo lectura, historial intacto,
concurrencia real PostgreSQL y ninguna alteración automática de saldos históricos.
No incluye adjuntos, tercer tiempo, pasarelas ni pronósticos automáticos.

## Contratos y operación

Primero configurar la moneda/precio desde Finanzas. `GET /api/tournaments/{id}/finance`
incluye `budget` (actual o null), `budgetHistory` y el precio real en `entryFee`.

- `PUT /api/tournaments/{id}/finance/budget`: `lines` con `category`/`amount`,
  `estimatedPaidEntries`, `reservePercent`, `reason`, `expectedVersion` del ledger.
- `POST /api/tournaments/{id}/finance/budget/apply-price`: `expectedBudgetRevision`
  y `expectedVersion`; el servidor calcula el importe, no acepta un precio del cliente.

Escrituras con CSRF y módulo habilitado; historial consultable en solo lectura al
deshabilitarlo. Permisos se heredan de Finanzas, nunca de un dueño enviado por el
navegador. 400 para reglas inválidas, 409 para versiones desactualizadas. Compartir
la versión del ledger serializa cambios de presupuesto/precio frente a pagos.

Aplicar `20261211132110_AddTournamentBudgets` en cada base de cliente, con la fábrica
de diseño y la conexión explícita del Slice 18. Solo agrega tablas de revisiones y
categorías; no cambia precios ni movimientos existentes. La fórmula queda versionada
como 1 para conservar su significado histórico en futuras extensiones.

## Verificación — 2026-12-11

- Backend en WSL, SDK 10.0.405 / runtime 10.0.16: restore y compilación correctos,
  **199/199 tests**, cero omitidos, con integración PostgreSQL habilitada y segunda
  base vacía. Incluye redondeo, cero estimados, revisiones, moneda, permisos/CSRF,
  aislamiento entre clientes y ambas órdenes de commit de aplicación/pago concurrentes.
- Frontend: **86/86 tests** y build correctos. Cubre confirmación explícita, módulo
  en solo lectura, precio congelado, ausencia de sugerencia y contratos/versiones.
- Migración aplicada a la base de pruebas y modelo EF sin diferencias pendientes.
  Verificador de capas correcto. NuGet con transitivas y npm sin vulnerabilidades.
- Navegador con cuenta/torneo ficticios: guardar total 100 ARS, reserva 10% y
  estimación de 3 produce 36,67 ARS sin alterar el precio vigente de 110 ARS;
  confirmar aplica 36,67 y conserva ambas cifras, actor y fecha en una nueva revisión.
  Historial consultado y sesión cerrada; servicios temporales detenidos.

Rama `codex/tournament-budgets`, basada en el commit local de Slices 18–19. No
publicada ni integrada todavía. No se realizaron pagos reales ni despliegue público.
