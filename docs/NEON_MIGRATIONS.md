# Migraciones de la beta

Render debe seguir en `After CI Checks Pass` sobre `main` con los filtros de la API. Cada push a main comprueba el historial de neondb después de los controles de secretos, backend y frontend, incluso si Render omite el despliegue por sus filtros. Un despliegue manual puede saltarse esta protección.

## Preparación única

1. Verificar que la base del cliente inicial tenga el historial EF completo hasta `20261219120829_EditGameFactions`. Ejecutar [el script de permisos](../scripts/neon-migrator.sql) como propietario. No usar en otras bases de clientes.
2. Configurar una clave aleatoria exclusiva y habilitar LOGIN para bf_migrator desde una sesión administrativa segura. No guardar la clave en consultas, archivos ni logs. Verificar que solo tenga lectura del historial y ejecución de apply_step sobre los objetos de la aplicación.
3. Restringir el entorno GitHub Actions `neon-staging` a la rama main. Configurar la variable `NEON_HOST` con el host directo sin protocolo ni puerto y el secreto `NEON_MIGRATOR_PASSWORD`. Revisar especialmente los cambios de workflows y scripts antes de integrar. Los PR no ejecutan el job de Neon.

## Operación

El plan se genera sin credenciales. Solo se automatizan adiciones simples de columnas de tipos permitidos, opcionales o con NOT NULL y valor constante entero o booleano. Revisar también su compatibilidad con la API anterior. La función valida cada operación y registra su versión EF. Un fallo durante el lote revierte la transacción. Una verificación posterior o despliegue fallido no revierte cambios ya confirmados.

Ante un bloqueo, comprobar conectividad, permisos e historial. Generar el SQL desde la última migración aplicada hasta la versión objetivo del commit revisado con `dotnet tool run dotnet-ef migrations script ORIGEN DESTINO -p backend/TournamentManager.Infrastructure -s backend/TournamentManager.Api`. Revisar el SQL completo, incluidos índices, restricciones, conversiones y posibles pérdidas. Probar en una copia y verificar recuperación antes de aprobar. Coordinar una ventana de mantenimiento si la API activa resulta incompatible.

Solo tras aprobación manual, ejecutar el SQL revisado con el propietario, incluido el registro EF. Nunca marcar una migración como aplicada sin ejecutarla. Reintentar el job fallido del mismo commit si sigue vigente y comprobar el despliegue de Render y la disponibilidad de la API. No reintentar una versión anterior si main avanzó.

Prueba local sin credenciales con `python3 -m unittest discover -s scripts -p test_neon_migrations.py`.

## Slice 24 — Retiros

La creación de `tournament_withdrawals` requiere revisión manual. Antes de
desplegar la API, revisar y ejecutar [el script del Slice 24](../scripts/neon-slice24.sql)
sobre la base con `PlanSwissRounds` aplicada. Verificar la migración
`20261222190238_PlayerWithdrawals` y los permisos SELECT e INSERT del rol de la API.

## Slices 25–27

Revisar [el script de Tercer tiempo](../scripts/neon-slice27.sql) tras aplicar PlayerWithdrawals. La nueva tabla requiere SELECT e INSERT del rol de la API. Verificar el historial antes de desplegar.
