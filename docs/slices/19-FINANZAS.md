# Slice 19 — Finanzas manuales del torneo

Confirmado el 2026-12-07: moneda por torneo elegida por el organizador, dos
decimales, pagos parciales y exenciones totales o por importe. Solo el organizador
propietario con rol vigente consulta y escribe. Correcciones por anulación con
motivo e historial. Sin cobros, pasarelas, transferencias ni consecuencias deportivas.

Entrega inicial: configurar moneda/precio de inscripción; registrar pagos y
exenciones de inscriptos; gastos por categoría; consultar ingresos, egresos,
saldo de caja y deuda individual. Las exenciones reducen deuda, no son ingresos.
Moneda y precio quedan fijos desde el primer movimiento, incluso si después se
anula. Los sobrepagos se muestran como crédito del jugador, sin devolución
automática. Ambas reglas fueron confirmadas el 2026-12-07.

El módulo debe estar habilitado por plataforma para configurar o registrar/anular
movimientos. Deshabilitarlo conserva todas las consultas autorizadas. Versiones
esperadas evitan sobrescrituras concurrentes. Auditoría con actor, fecha, concepto
y motivo de anulación; no borrar movimientos.

Presupuestos, precio sugerido, comprobantes adjuntos y tercer tiempo quedan para
entregas posteriores, no se agregan silenciosamente a este primer módulo.

## Contratos

Todos bajo `/api/tournaments/{id}/finance`, con rol vigente y propiedad del torneo:

- GET: configuración, ingresos reales, gastos, saldo de caja, deuda/crédito de cada
  inscripto e historial. También disponible si plataforma deshabilita el módulo.
- PUT: `currency` (tres letras), `entryFee`, `expectedVersion` (0 inicialmente).
- POST `/entries`: `kind` (`Payment`, `Exemption`, `Expense`), `playerId` para pagos
  y exenciones (null en gastos), `amount`, `category`, `description`, `expectedVersion`.
- POST `/entries/{entryId}/void`: `reason`, `expectedVersion`.

CSRF en escrituras; actor y fecha provienen del servidor. Versiones stale devuelven
409; errores de importe/inscripción/configuración 400. El módulo deshabilitado
devuelve 403 con `code=module_read_only`, conservando GET. Un organizador ajeno
recibe 404; revocar el rol invalida acceso incluso con cookie existente.

Importes de movimientos positivos, máximo 1.000.000.000 y dos decimales; precio
admite cero. La moneda es una etiqueta de tres letras, sin conversión ni validación
contra un proveedor financiero. La suma de exenciones activas no supera el precio;
para exención total se registra ese importe. Caja = pagos activos − gastos activos.
Deuda = máximo(0, precio − exenciones − pagos); crédito = máximo(0, pagos + exenciones − precio).
Anular conserva importe, concepto, actor y fecha originales y agrega actor, fecha
y motivo de anulación. No hay devoluciones automáticas ni edición de movimientos.

La pantalla se abre desde «Consultar finanzas» en el detalle del torneo. No se
mezclan monedas ni saldos entre torneos. El módulo no condiciona inscripciones,
presentaciones, inicio, resultados, cierre ni publicación.

## Verificación local — 2026-12-10

- Backend en WSL Ubuntu con SDK 10.0.405 y runtime 10.0.16: restore y compilación
  correctos; **177/177 tests**, cero omitidos, con PostgreSQL real y segunda base
  vacía para aislamiento de clientes. Cubre roles revocados, propiedad, CSRF,
  cookies e IDs entre clientes, bloqueos de módulo y concurrencia de movimientos.
- Frontend: instalación `npm ci`, **81/81 tests** y build correctos. Se limita
  Vitest a dos workers para evitar saturación del entorno y esperas intermitentes.
- `dotnet-ef database update` correcto; `has-pending-model-changes` no detecta
  diferencias. Fábrica de diseño con selección explícita de conexión verificada.
- Auditorías NuGet (incluidas transitivas) y npm sin vulnerabilidades reportadas
  después de actualizar Microsoft/Identity a 10.0.16 y OpenAPI a 2.13.0.
- Verificador de capas y `git diff --check` correctos.
- Navegador local con datos ficticios: login, panel de clientes, consulta financiera,
  pago de 125 ARS sobre precio de 100 (crédito de 25), anulación con motivo e
  historial preservado, deuda restaurada y cierre de sesión. Servicios temporales
  detenidos al terminar. No se hicieron pagos reales ni se conectó una pasarela.

Pendientes externos: revisión/PR, configuración operativa de clientes y prueba
real de Google con credenciales; no se desplegó públicamente.
