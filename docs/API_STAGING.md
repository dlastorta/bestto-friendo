# API de pruebas

Desde la raíz, construir con `docker build -t bestto-api:staging .`.
La imagen escucha en el puerto 8080. Para verificarla localmente, usar
`docker run --rm -p 127.0.0.1:5081:8080 --env-file /ruta/privada/api.env bestto-api:staging`.
El host de PostgreSQL debe ser accesible desde el contenedor.

## PostgreSQL

La imagen arranca con `Deployment__HealthOnly=true`. Solo permite las sondas
de salud. En Staging con ese bloqueo activo, `Deployment__MigrateInitialDatabase=true`
aplica las migraciones de la base inicial al arrancar. Usar solo en la base de
pruebas designada. Después quitar la opción y reemplazar la conexión de migración
por la de ejecución. No habilitar otras rutas hasta completar las verificaciones
de origen, correo, sesiones y acceso restringido.

Usar una base de pruebas separada. Con la conexión de migración en
`ConnectionStrings__TournamentDb`, ejecutar `dotnet tool restore` y
`dotnet tool run dotnet-ef database update --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api`.
Usar otra identidad para la aplicación, con acceso a datos y secuencias,
sin propiedad del esquema. Para PostgreSQL remoto exigir TLS con verificación
del servidor (`SSL Mode=VerifyFull`). Guardar la conexión en secretos del servidor.

## Origen de pruebas

- Definir `Accounts__PublicBaseUrl=https://bestto-friendo.pages.dev` y
  `AllowedHosts=bestto-friendo.pages.dev` si se conserva ese Host en la API.
- Enrutar únicamente `/api/*` desde el mismo origen HTTPS. El proxy debe conservar
  el host, limpiar cabeceras reenviadas y evitar el acceso directo al servidor.
  Revisar [protección del proxy](ABUSE_PROTECTION.md) antes de habilitarlo.
- Restringir el entorno a los participantes de la prueba. Configurar correo
  de prueba, persistencia protegida de claves de Data Protection y recuperación
  de cuentas antes de admitir usuarios. No copiar claves de desarrollo.
- Comprobar disponibilidad en `/api/health/ready`, sesión, CSRF y persistencia
  después de reiniciar. No habilitar Swagger en Staging.
