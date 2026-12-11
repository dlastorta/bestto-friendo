# Slice 21 — Comprobantes de gastos

Alcance confirmado el 2026-12-11: archivos opcionales PDF/JPG/PNG de hasta 5 MB,
solo para el organizador propietario con rol vigente. Reemplazar conserva historial;
deshabilitar Finanzas permite consultar/descargar pero impide adjuntar/reemplazar.
No se alteran importes, saldos, reglas deportivas ni visibilidad pública.

## Comportamiento y criterios de aceptación

- Un comprobante vigente por gasto, con revisiones anteriores descargables. Cada
  carga conserva nombre, tipo, tamaño, SHA-256, actor y fecha. Reemplazo con motivo.
- Solo gastos vigentes admiten cargas; anular el gasto conserva sus comprobantes
  para consulta. Pagos y exenciones quedan fuera de este slice.
- Nombres de hasta 180 caracteres sin rutas ni controles; motivo hasta 500.
  Límite técnico: 5 MiB (5.242.880 bytes). Validar extensión, MIME y firma binaria.
- Descarga como attachment, no-store, nosniff y CSP sandbox. No se ofrece visor
  embebido ni URL pública. Esta validación no equivale a análisis antivirus.
- Historial y contenido aislados en la base del cliente; autorización antes de
  leer bytes o aceptar el cuerpo. Escrituras con CSRF y versión financiera esperada.
- Guardado atómico de metadatos, bytes y versión: conflictos no dejan adjuntos
  huérfanos. El bloqueo del módulo mantiene el comportamiento del Slice 19.

## API

Base: `/api/tournaments/{id}/finance/entries/{entryId}/receipts`.

- POST con cuerpo binario, `Content-Type` PDF/JPEG/PNG, `X-CSRF-TOKEN`,
  `X-Finance-Version` y `X-Receipt-Name` codificado con encodeURIComponent.
  `X-Receipt-Reason`, también codificado, es obligatorio para reemplazos.
  Devuelve la vista financiera actualizada, incluyendo metadatos del historial.
- GET `/{receiptId}` descarga una revisión, siempre verificando torneo, gasto,
  cliente y propietario. No basta conocer el ID del archivo.
- 400 formato/regla/CSRF; 401 sin sesión; 403 rol o módulo en solo lectura;
  404 ajeno/inexistente; 409 versión desactualizada; 413 tamaño; 429 límite de uso.

Solo la ruta binaria admite 5 MiB. Las demás conservan el límite global configurado.
Uploads y descargas comparten la política de operaciones costosas, además de los
límites globales y por identidad. El lector acotado también controla cuerpos sin
Content-Length. No hay reintentos automáticos.

## Persistencia y operación

Metadatos en `expense_receipts`; contenido bytea en `expense_receipt_contents`,
cargado únicamente para descargar. Ambos se confirman con la versión del ledger
en una transacción de la base del cliente. No se requiere proveedor de archivos.
El historial consume espacio en esa base y debe incluirse en backups; no hay
borrado ni deduplicación automática. No habilita despliegue público.

Aplicar `20261211214758_AddExpenseReceipts` en cada base de cliente con conexión
explícita y la fábrica de diseño existente. Solo agrega dos tablas; conserva los
movimientos previos. El downgrade se rechaza si eliminaría comprobantes históricos.

## Verificación — 2026-12-11

- WSL Ubuntu, SDK 10.0.405/runtime 10.0.16: restore/compilación correctos y
  **216/216 tests**, cero omitidos, con PostgreSQL real y segunda base vacía.
  Incluye privacidad entre clientes, rol revocado, CSRF, historial, descarga exacta
  de bytes, tamaño/firma y ambas órdenes de commit de comprobante/anulación.
- Frontend: **89/89 tests** y build correctos. Pruebas de historial en solo lectura,
  límite de tamaño y carga con CSRF/versión, sin cambiar saldos.
- Migración aplicada en la base de pruebas y desde cero en la segunda base;
  modelo EF sin diferencias. Verificador de capas y git diff --check correctos.
- Auditorías NuGet (transitivas incluidas) y npm sin vulnerabilidades detectadas.
  npm requirió repetir la consulta fuera del aislamiento de red por error DNS.
- Navegador local: login con cuenta ficticia, gasto de 10 ARS, reemplazo de PDF
  por PNG de prueba con motivo; se verificaron revisión 2 vigente y revisión 1
  anterior, actor y fecha. El gasto permanece asociado al comprobante.
- Pendiente visual: la captura del evento de descarga en el navegador integrado
  expiró y reinició la automatización; no se afirma haber validado el archivo
  descargado por esa vía. La API sí pasó comparación exacta de archivos en tests.
  Servidores temporales detenidos. No se usaron comprobantes ni pagos reales.

Para repetir: preparar una segunda base vacía por corrida, configurar
`ConnectionStrings__TournamentDb` y `CLIENT_ISOLATION_CONNECTION`, ejecutar
`RUN_POSTGRES_INTEGRATION=true dotnet test TournamentManager.slnx` en Linux,
`python3 scripts/verify_structure.py`, la auditoría NuGet con transitivas y,
en frontend, `npm test -- --run`, `npm run build` y `npm audit --audit-level=high`.
Aplicar migraciones con la fábrica de diseño en cada base antes del uso manual.

Rama `codex/expense-receipts`, basada en `fedb7d9` del PR #21. El usuario informó
su integración, pero al verificar el remoto main todavía apuntaba a `9a4a7f8`
(PR #20); se conservó la base de Finanzas. Antes del próximo PR, comprobar
nuevamente main y ajustar la base si corresponde.
