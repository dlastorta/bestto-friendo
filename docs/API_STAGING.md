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

## Conexión privada de Pages

La rama principal se publica con raíz `frontend` y salida `dist`. La función
`functions/api/[[path]].js` acepta solo el origen de producción de Pages.
Las vistas previas no pueden usar el proxy. Las sondas no reciben cookies.
El sitio de pruebas muestra el estado de los servicios mientras falte correo.
El resto de la aplicación sigue disponible en desarrollo local.

1. Configurar en Render `Deployment__MigrateInitialDatabase=false`, conservar
   `Deployment__HealthOnly=true` como respaldo y activar `Deployment__PrivatePages=true`
   en Staging. Este modo tiene prioridad y nunca ejecuta migraciones.
2. Usar el mismo secreto aleatorio de al menos 32 caracteres en
   `Deployment__PagesKey` (Render) y `PAGES_KEY` (secreto de producción de Pages).
   Configurar `Deployment__InvitedEmail` solo en Render. Nunca usar variables VITE
   para estos valores. Al rotar la clave, volver a desplegar ambos servicios.
3. Conservar el origen público exacto sin barra final. Las peticiones de sesión
   requieren la clave del proxy. El servidor fija esquema y host desde la
   configuración y exige Origin exacto, JSON y CSRF para login y logout.
   GET de perfil y CSRF y POST de login y logout son las únicas rutas privadas.
   La invitación no crea una cuenta ni elude la confirmación. Las cookies
   __Host- usan Secure, HttpOnly, Path=/ y SameSite Lax (sesión) o Strict (CSRF).
4. Comprobar sondas 200, perfil anónimo 401, login sin CSRF 400, registro 404
   y acceso directo a perfil en Render 404. No registrar tokens ni cookies.
   La API no confía en las IP reenviadas por el navegador. Los límites por IP
   pueden compartirse entre visitantes detrás del proxy.

## Correo de prueba por HTTPS

Usar una cuenta de Resend con el mismo correo que `Deployment__InvitedEmail`.
El [remitente de prueba](https://resend.com/docs/knowledge-base/403-error-resend-dev-domain)
solo entrega al titular de la cuenta. En Render, seleccionar
`Accounts__EmailProvider=Resend` y guardar una clave restringida a envío en
`Accounts__Resend__ApiKey`. La clave es exclusiva del backend. Nunca copiarla
a Pages, al repositorio, a los logs ni al chat.

La API envía texto a través de `https://api.resend.com/emails`. No sigue
redirecciones ni cambia a SMTP ante un error. Si falta la clave o el destinatario
no coincide, no envía. Para volver al transporte anterior, seleccionar `Smtp`.
En desarrollo se conserva Mailpit por defecto.

La selección del transporte no abre rutas. Antes de probar con una cuenta real
hay que habilitar el flujo privado de confirmación y recuperación en la API,
el proxy y React, persistir las claves y otorgar permisos mínimos de identidad.
Verificar la entrega en el buzón invitado y el uso único de los enlaces.
Mantener bloqueado el registro público.

## Beta privada de organizador

En Staging, mantener PrivatePages y HealthOnly y activar
`Deployment__OrganizerBeta=true` únicamente después de preparar el entorno.
El modo anterior sigue disponible al desactivar OrganizerBeta. La interfaz de
Pages se publica con el formulario privado, pero la API decide el acceso.

- Montar un archivo secreto `/etc/secrets/beta-key.xml` generado por ASP.NET
  Core Data Protection para este entorno. El anillo es de solo lectura.
  Rotar antes del vencimiento conservando las claves anteriores como otros
  XML del directorio hasta que expiren sesiones y enlaces. No subir XML a Git.
- Preparar manualmente el perfil invitado en la base inicial, sin contraseña
  ni email confirmado, con roles TournamentOrganizer y CatalogAdmin. Mantener
  a la API sin permisos de escritura en roles ni habilitaciones. El bloqueo
  FOR SHARE de módulos necesita UPDATE de una columna como Version.
- En Mi cuenta, solicitar verificación, abrir el enlace y elegir
  la primera clave al verificar el email. Los enlaces se
  consumen en la interfaz desde el fragmento. Solo se admite el email invitado.
- Comprobar catálogo, reglas, inscripción manual, presentación, inicio, rondas,
  resultados y cierre. Finanzas y Tercer tiempo respetan los permisos por cliente.
  Sin registro público, publicación, Google ni enlaces de inscripción.
- Verificar 401 en catálogo anónimo, 404 en registro y perfil directo por
  Render, y rechazo de escrituras sin CSRF. Verificar acceso tras un reinicio.

## Antes de habilitar cuentas y funcionalidades de negocio

- Definir `Accounts__PublicBaseUrl=https://besttofriendo.com` y
  `AllowedHosts=besttofriendo.com` si se conserva ese Host en la API.
- Enrutar únicamente `/api/*` desde el mismo origen HTTPS. El proxy debe conservar
  el host, limpiar cabeceras reenviadas y evitar el acceso directo al servidor.
  Revisar [protección del proxy](ABUSE_PROTECTION.md) antes de habilitarlo.
- Restringir el entorno a los participantes de la prueba. Configurar correo
  de prueba, persistencia protegida de claves de Data Protection y recuperación
  de cuentas antes de admitir usuarios. No copiar claves de desarrollo.
- Comprobar disponibilidad en `/api/health/ready`, sesión, CSRF y persistencia
  después de reiniciar. No habilitar Swagger en Staging.

## Beta por invitación en besttofriendo.com

Al abrir https://bestto-friendo.pages.dev/#perfil, el navegador reemplaza la
dirección por https://besttofriendo.com/#perfil antes de iniciar React. Conserva
ruta, parámetros y fragmento. Los enlaces de activación y recuperación mantienen
el token en el fragmento. La redirección requiere JavaScript. No se transfieren
cookies ni se redirigen llamadas a la API, vistas previas o desarrollo local.

Esta variante reemplaza la prueba de buzón único al configurar en Render
Accounts__PublicBaseUrl=https://besttofriendo.com (sin barra final). Conservar
PrivatePages, OrganizerBeta, la clave de Pages y la protección de cookies.
Mantener Deployment__InvitedEmail para el titular y sus roles persistidos.
Configurar Deployment__InvitedOrganizers en Render con correos separados por
comas. Ausente o vacío admite solo al titular. Nunca publicar la lista ni
incluirla en Vite. Usar únicamente direcciones de confianza, pues cada invitado
puede administrar el catálogo compartido y organizar sus propios torneos.

Verificar antes el dominio en Resend y activar el certificado de Pages. El
remitente es noreply@besttofriendo.com. La API conserva el registro general
cerrado. Desde Mi cuenta, solicitar verificación, abrir el enlace y elegir
la primera clave. La API debe admitir POST `/api/auth/activate` antes de publicar
el frontend. La verificación y el cambio de contraseña se confirman en una sola
transacción. Si el email ya fue verificado, usar Recuperar contraseña. El perfil inicial se llama
Jugador y puede editarse. La contraseña inicial aleatoria no se envía ni se
acepta una clave propuesta antes de verificar la casilla.

Los permisos adicionales son exclusivos del entorno de beta y se validan en
cada petición. Quitar la dirección de la lista y redesplegar revoca la sesión
sin borrar el historial. No se otorgan permisos de plataforma ni acceso a
torneos ajenos. La publicación pública y Google siguen deshabilitados.
Probar con una dirección invitada controlada antes de distribuir el enlace.
Para volver a la prueba original, quitar la lista y restaurar la URL de Pages.

### Bienvenida individual desde el dominio

La lista de Render habilita el acceso. El envío es una operación manual separada.
Usar Node 24 LTS o posterior en una única máquina con el mismo usuario.
Verificar el despliegue activo y revisar los envíos previos en Resend antes
del primer lote. En una sesión privada configurar `Deployment__InvitedOrganizers`
con la lista vigente y `BETA_RECIPIENTS` solo con los destinatarios solicitados
que aún no tengan invitación. Ambas listas se separan por comas. Se ignoran
mayúsculas y espacios exteriores, se conservan puntos y alias.

1. Validar con `node scripts/beta-welcome.mjs` sin enviar.
2. Ejecutar `./scripts/send-beta-welcome.ps1 -Dialog` desde PowerShell 7 en Windows.
   Omitir `-Dialog` para usar la consola en vez del formulario.
   Ingresar una clave temporal de Resend de solo envío para besttofriendo.com
   en el prompt oculto. No reutilizar la clave de la API. Revocar la temporal
   al terminar. La alternativa en otros sistemas es inyectar `RESEND_API_KEY`
   desde el gestor de secretos y ejecutar `node scripts/beta-welcome.mjs --send`.
3. Verificar la entrega en Resend. Aceptado significa que Resend devolvió un
   identificador. El número de fila corresponde al orden de direcciones únicas.

Conservar y proteger `~/.bestto-friendo/welcome.sqlite` fuera de Git. Contiene
huellas de direcciones, estado, hora de reserva e identificador de Resend.
La reserva se escribe antes de cada petición. Si el estado es incierto,
el proceso se detiene. Revisar el proveedor y excluir esa dirección al continuar
con el resto. No borrar el registro para reintentar. Otra máquina sin la misma
base pierde la protección local una vez vencida la [idempotencia de Resend](https://resend.com/docs/dashboard/emails/idempotency-keys).
Probar sin red con `node --test scripts/beta-welcome.test.mjs`.
