# Slice 17 — Verificación, recuperación y Google

Confirmado el 2026-12-04: SMTP configurable con buzón local; email verificado obligatorio también para cuentas existentes. Google solo se vincula a una cuenta existente desde una sesión autenticada, nunca por coincidencia de email.

Registro envía enlace de confirmación y no inicia sesión. Reenvío y recuperación responden de forma genérica sin revelar existencia de cuentas. Enlaces con tokens de Identity, propósito separado y vencimiento; recuperación invalida las sesiones anteriores. Las cuentas existentes no se marcan verificadas automáticamente: deben solicitar el enlace. Tokens y contraseñas no se registran en logs ni se guardan en el navegador.

Google es opcional por configuración. El servidor valida el flujo OAuth y exige email verificado del proveedor. Una identidad Google desconocida puede crear cuenta/perfil sin roles; si el email ya existe, debe iniciar sesión por el método anterior y vincular explícitamente. Vincular exige sesión vigente y CSRF al comenzar, y comprobar la misma cuenta al regresar. No se permite desvincular el único método de acceso; recuperar por correo permite establecer una contraseña local.

No incluye MFA, administración de sesiones por dispositivo, cambio de email ni recuperación manual sin acceso al correo. El despliegue público sigue pendiente de configuración HTTPS, proxy confiable y claves Data Protection persistidas/protegidas.

## Contratos

Todas las escrituras requieren CSRF. Reenvío, recuperación, confirmación, reset e inicio Google comparten el límite existente de 20 peticiones/minuto por IP.

| Ruta | Datos / respuesta |
|---|---|
| POST `/api/auth/confirmation` | `{ email }`; 204 genérico |
| POST `/api/auth/recovery` | `{ email }`; 204 genérico; solo envía a cuentas verificadas |
| POST `/api/auth/confirm-email` | `{ email, token }`; 204 o 400 genérico |
| POST `/api/auth/reset-password` | `{ email, token, password }`; 204 o 400 genérico |
| GET `/api/auth/providers` | `{ google }`; sin secretos |
| POST `/api/auth/google/start` | Formulario con antiforgery; `?link=true` exige sesión |
| GET `/api/auth/google/callback` | Callback reservado al middleware OAuth |
| GET `/api/auth/google/complete` | Consume ticket externo y redirige a origen fijo |
| GET `/api/auth/methods` | Sesión; `{ hasPassword, hasGoogle }` |
| POST `/api/auth/google/unlink` | Sesión y contraseña local existente; 204 y cierre de sesiones, o 409 |

Los endpoints de cuenta no se cachean. Tokens no se devuelven por HTTP ni se guardan en localStorage. Confirmar dos veces devuelve enlace inválido; reset cambia SecurityStamp, invalidando tokens previos y todas las cookies. Login mantiene error genérico para credenciales, bloqueo o email pendiente. Google no concede roles y una colisión de email no crea otro perfil ni vincula automáticamente.

## Configuración local y SMTP

`docker compose up -d mailpit` inicia el buzón en `http://localhost:8025`. Development usa SMTP `localhost:1025`, sin TLS exclusivamente en loopback. Los tests sustituyen el remitente por un buzón en memoria; otra prueba usa un servidor SMTP local controlado. Ninguna prueba depende de Mailpit o Google reales.

Variables de entorno:

- `Accounts__PublicBaseUrl`: origen visible del frontend, por ejemplo `http://localhost:5173` en desarrollo. Sin ruta, query o fragmento; HTTPS fuera de Development. No se deriva del encabezado Host.
- `Accounts__Smtp__Host`, `Accounts__Smtp__Port`, `Accounts__Smtp__From`.
- `Accounts__Smtp__StartTls=true` para SMTP remoto (habitualmente puerto 587).
- `Accounts__Smtp__Username`, `Accounts__Smtp__Password` mediante secretos, nunca en git.

Un fallo de entrega no revela existencia de cuenta: se registra un error operativo sin contenido y el usuario puede reenviar. No se implementa cola/reintento automático de correo en esta entrega. Configurar y probar el transporte antes de usar cuentas reales.

## Google

Crear un cliente OAuth de tipo aplicación web y configurar su pantalla de consentimiento. Para el frontend local con proxy Vite, registrar exactamente `http://localhost:5173/api/auth/google/callback` como URI autorizada. Usar el mismo host y puerto durante todo el flujo; si se usa HTTPS u otro puerto, registrar esa URL exacta.

Configurar fuera del repositorio `Authentication__Google__ClientId` y `Authentication__Google__ClientSecret`, o usar `dotnet user-secrets` con el proyecto API y claves `Authentication:Google:ClientId` / `Authentication:Google:ClientSecret`. API tiene UserSecretsId configurado. No pegar credenciales en issues, PRs ni documentación.

Al coincidir con un email local existente, primero ingresar con contraseña y luego «Vincular Google a mi cuenta». La vuelta desde Google exige la misma sesión y SecurityStamp que inició la vinculación. Un Google ya vinculado a otro usuario se rechaza. Para una cuenta creada solo con Google, recuperación por email permite definir contraseña antes de desvincular Google.

Referencias oficiales: [Google en ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/google-logins?view=aspnetcore-10.0) y [confirmación y recuperación](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/accconfirm?view=aspnetcore-10.0).

## Transición y operación

No hay migración nueva: se reutilizan campos y tablas Identity existentes. No se marca ninguna cuenta antigua como verificada. Cookies antiguas sin SecurityStamp se rechazan; sus dueños deben verificar email e ingresar nuevamente. Roles, perfiles, mazos y torneos permanecen asociados al mismo ID.

Antes de despliegue público: configurar origen HTTPS real, proxy confiable, protección/persistencia de claves Data Protection, entrega SMTP y monitoreo/límites de abuso del entorno. Perder las claves invalida cookies y enlaces pendientes. No se autoriza despliegue público con esta entrega.

## Verificación — 2026-12-04

- Restore/build backend en WSL Ubuntu 24.04; 145/145 tests con `RUN_POSTGRES_INTEGRATION=true` y PostgreSQL 16 real en base exclusiva `slice17_tests`. Todas las migraciones previas aplicadas; EF confirma ausencia de cambios de modelo pendientes.
- Frontend: 70/70 tests, build TypeScript/Vite y `npm ci` correctos. NuGet directo/transitivo y npm sin vulnerabilidades reportadas. Verificación de límites de capas correcta.
- Confirmación, propósito/expiración/reutilización de tokens, rechazo de cuentas antiguas sin verificar, recuperación e invalidación de dos sesiones comprobados. Fixtures de otros slices confirman explícitamente sus cuentas y sustituyen correo para seguir independientes de SMTP real.
- OAuth probado con middleware real y backchannel simulado: CSRF, state adulterado, PKCE, email verificado y cambio de sesión durante vinculación. Persistencia prueba colisión de email, identidad ya vinculada, creación sin roles y recuperación de cuenta Google antes de desvincular.
- SMTP probado con transporte MailKit real y un servidor loopback controlado; producción rechaza SMTP sin TLS. React verifica enlaces bajo StrictMode, confirmación explícita, CSRF, recuperación y protección del único método de acceso.

Pendientes: recorrido visual completo y prueba contra Google/SMTP reales con credenciales del entorno. Docker no estaba activo durante esta ejecución, por lo que no se levantó Mailpit de Compose. No se enviaron correos externos. Backend nativo Windows no ejecutado por el bloqueo conocido de Smart App Control; se usó WSL. CI remoto pendiente al abrir el PR.

Para reproducir: comandos de restore/test/build/auditoría del README con una base aislada y migrada. Manualmente: registrar → abrir Mailpit → confirmar enlace → ingresar; solicitar recuperación → elegir contraseña → comprobar que otra sesión devuelve 401. Configurado Google: probar nueva cuenta, colisión con email local, vinculación desde perfil, cancelar consentimiento, cambio de sesión durante vinculación y desvinculación con/sin contraseña local.

## Verificación local adicional — 2026-12-05/06

- Mailpit de Compose iniciado: correo real de registro recibido en el buzón local,
  bloqueo de ingreso antes de verificar, confirmación explícita por navegador,
  ingreso posterior y cierre de sesión comprobados con una cuenta ficticia.
- Solicitud de recuperación por navegador y recepción del enlace en Mailpit
  comprobadas. El usuario completó el cambio de contraseña en navegador y se
  verificó el mensaje «Contraseña actualizada. Iniciá sesión nuevamente.».
  La revocación de sesiones y el rechazo de tokens reutilizados están cubiertos
  por tests automatizados; no se afirma un nuevo login manual tras el cambio.
- Corregido el enlace recibido en una pestaña ya abierta: escucha hashchange,
  presenta la acción y retira el token de la URL sin recargar. Prueba de regresión
  y revisión visual del formulario corregido; no se envía automáticamente.
- 76/76 tests frontend y build correctos tras la corrección. Última suite backend:
  155/155 con PostgreSQL real, incluyendo las nuevas protecciones de consumo.
- Google real queda expresamente postergado por el usuario hasta disponer de
  credenciales OAuth. No se configuró SMTP externo ni despliegue público.
