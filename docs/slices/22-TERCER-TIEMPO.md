# Slice 22 — Tercer tiempo: evento e invitados

Confirmado el 2026-12-12: evento e invitados primero, módulo independiente de
Finanzas, carga manual del organizador propietario. Habilitación por plataforma
para cada cliente; deshabilitado permite consulta, sin nuevas escrituras.

## Entrega y decisiones de implementación

Un evento opcional por torneo, con nombre obligatorio, lugar y fecha opcionales.
El organizador agrega invitados por nombre, incluso si no compiten ni tienen
cuenta. No se crean inscripciones ni credenciales. Nombres repetidos son válidos:
cada invitado tiene identidad propia. No se importan participantes automáticamente.

Respuesta manual Sí / No / No sabe / No contesta, separada de asistencia efectiva.
Por defecto no contesta y asistencia sin marcar. El organizador puede corregir
nombre, respuesta y asistencia con motivo; igual para los datos del evento.
Cada guardado conserva una revisión inmutable con actor, fecha y motivo. No hay
borrado ni conciliación de invitados con cuentas en esta entrega.

Datos privados del organizador propietario con rol vigente, también después de
finalizar o publicar el torneo. No aparecen en resultados públicos. El estado
deportivo no bloquea su gestión ni cambia al guardar el evento.

Sin compras, reparto, pagos, liquidaciones, enlaces para responder ni invitaciones
por correo. Ninguna operación cambia finanzas o puntaje del torneo.

## Contratos

- `GET/PUT /api/tournaments/{id}/third-time`: consulta y configuración.
- `POST /api/tournaments/{id}/third-time/guests`: invitado nuevo.
- `PUT /api/tournaments/{id}/third-time/guests/{guestId}`: revisión de invitado.
- `PUT /api/platform/clients/{id}/third-time`: habilitación independiente.

Escrituras con CSRF y versión esperada; conflicto 409, validación 400,
ajeno/inexistente 404, rol insuficiente 403. Módulo deshabilitado: 403 con
`module_read_only`, sin impedir GET privado. La API devuelve estado vigente e
historial; el frontend no reconstruye reglas de negocio.

## Persistencia y aceptación

Agregado independiente del torneo y del ledger, persistido en la base del cliente.
Guardar revisión y versión es atómico. La escritura conserva un bloqueo compartido
en el registro central del cliente: deshabilitar espera commits admitidos y bloquea
los siguientes. El historial previo de módulos se identifica como Finance.
Migración versionada en todas las bases; downgrade bloqueado si perdería historia.

## Verificación ejecutada el 2026-12-12

- Restore y build backend con SDK 10.0.405/runtime 10.0.16 en WSL: sin errores ni
  advertencias. Suite completa: **226/226 tests**, cero omitidos, con PostgreSQL
  real y segunda base nueva para aislamiento de clientes.
- Casos nuevos: reglas e historial, respuestas y asistencia independientes,
  habilitaciones independientes, HTTP con dependencias controladas, CSRF,
  organizador ajeno/rol revocado, conservación de lectura, creación concurrente y
  correcciones simultáneas sin revisiones huérfanas. Deshabilitar espera la
  escritura admitida; las siguientes fallan sin guardar.
- `npm ci`, suite completa **95/95 tests** en 23 archivos y build frontend correctos.
- Auditorías NuGet con transitivas y npm: ninguna vulnerabilidad detectada.
- Migración `20261212160021_AddThirdTimeEvents` aplicada; modelo EF sin diferencias.
  Verificador de capas y `git diff --check` correctos.
- Navegador local con cuenta ficticia: habilitación independiente, alta de invitado
  sin cuenta, corrección Sí/asistencia con motivo, versiones anteriores visibles,
  deshabilitación y consulta sin controles de escritura. Finanzas conservó su estado.

Aplicar la migración en cada base antes de actualizar la aplicación. Las nuevas
habilitaciones comienzan apagadas; el historial anterior se conserva como Finance.
El downgrade rechaza eliminar eventos o historial de habilitaciones de Tercer tiempo.
El crecimiento del historial debe incluirse en backups; no hay política de purga
en esta entrega. CI del PR queda pendiente al preparar la revisión.
