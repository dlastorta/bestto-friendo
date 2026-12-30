# Protección de consumo de la API

Ampliación autorizada del Slice 17 el 2026-12-05. No modifica reglas deportivas,
autorización ni CSRF. Usa componentes de ASP.NET Core/.NET en API, sin paquetes
adicionales ni cambios de esquema.

## Valores iniciales

Slice 21: solo POST de comprobantes de gastos admite un cuerpo binario de 5 MiB;
las demás rutas conservan MaxRequestBodyBytes. Kestrel y el lector de Application
limitan el cuerpo, incluso sin Content-Length. Cargas y descargas de comprobantes
usan además la política `expensive`. Ver [contrato](slices/21-COMPROBANTES.md).

Configuración `AbuseProtection`, por ejemplo `AbuseProtection__ConcurrentRequests=16`.
Valores positivos obligatorios. Ventanas fijas de un minuto, sin colas.

| Configuración | Predeterminado | Ámbito |
|---|---:|---|
| RequestsPerMinute | 3000 | Proceso completo, antes de autenticar |
| ConcurrentRequests | 32 | Simultáneas, incluida validación de cookie |
| UserRequestsPerMinute | 300 | Cuenta autenticada, todas sus sesiones |
| AnonymousRequestsPerMinute | 120 | IP sin sesión |
| WritesPerMinute | 60 | Escrituras por cuenta o IP anónima |
| AccountRequestsPerMinute | 20 | Login y operaciones sensibles de identidad por IP |
| EmailsPerMinute | 5 | Registro, confirmación y recuperación juntos, por IP |
| ExpensiveRequestsPerMinute | 12 | Generar/regenerar suizo, generar/iniciar/avanzar Top y metajuego, por cuenta o IP |
| MaxRequestBodyBytes | 1048576 | 1 MiB por solicitud |

Jugadores autenticados que comparten Wi-Fi tienen presupuestos individuales.
Identidad/correo conserva límites por IP para evitar eludirlos cambiando de cuenta;
registrar muchos jugadores desde una conexión puede requerir esperar o ajustar
el presupuesto operativo. No hay cupo por destinatario: ataques distribuidos
requieren además protección en el borde y límites del proveedor SMTP.

Rechazos: HTTP 429, ProblemDetails en español, `Cache-Control: no-store` y
`Retry-After` en segundos (orientativo para concurrencia). React muestra el mensaje
sin reintentar automáticamente. Content-Length se comprueba temprano; Kestrel
impone el máximo también en cuerpos sin longitud conocida y devuelve 413.
Es un límite de transporte, no una regla de formato de las listas de cartas.

El presupuesto global cubre también health checks y rutas inexistentes. La
supervisión debe distinguir 429 de indisponibilidad para evitar reinicios por
sobrecarga. Las ventanas fijas permiten ráfagas cerca del cambio de minuto.

## Proxy confiable

En modo PrivatePages la función de Cloudflare construye cabeceras nuevas y copia solo la IP de `CF-Connecting-IP` a `X-Pages-Client-IP`. La API usa esa dirección para los cupos únicamente después de autenticar la clave de Pages y validar la ruta. Sin una única dirección válida se conserva la IP de conexión. El límite global del proceso sigue vigente. Los health checks no usan esta vía. Las respuestas de Pages anuncian HSTS por 24 horas solo para el host actual.


Por defecto se ignoran cabeceras reenviadas. Configurar solo las IP del proxy
inmediato controlado en `ReverseProxy__KnownProxies__0`, etc. Se acepta un salto
de `X-Forwarded-For` y `X-Forwarded-Proto`. No se confía directamente en
`CF-Connecting-IP` ni se habilita confianza global.

El proxy debe sobrescribir cabeceras con datos verificados; impedir caminos
alternativos de acceso a la API. Si hay varios saltos, revisar la topología antes
de ampliar confianza. HTTPS, dominio/AllowedHosts y claves persistentes de cookies
siguen pendientes del despliegue. Este cambio no publica ningún servicio.

## Alcance y costos

Contadores en memoria por proceso: se reinician al reiniciar; cada réplica tiene
su propio presupuesto. No son cuotas distribuidas ni límites monetarios. La
admisión global precede las consultas de revalidación de cookie; el presupuesto
individual se aplica después de identificar la sesión.

Hay costos de tráfico y procesamiento hasta rechazar cada petición. Cloudflare
debe bloquear abuso antes de la API y controlar instancias, gasto y alertas.
Coordinar cuotas en el borde antes de agregar réplicas. No se introduce Redis.

## Verificación

`AbuseProtectionTests`: cuentas compartiendo conexión, cabeceras falsas, cupo
global, escrituras, correo, generación, tamaño declarado, concurrencia con fallo
y proxies explícitos, sin servicios externos. `RateLimit.test.ts`: mensajes 429
sin reintentos. Fixtures grandes de PostgreSQL elevan exclusivamente el cupo de
correo de su servidor de prueba para preparar jugadores y usan buzón falso.

Verificado el 2026-12-05: 155/155 tests backend en WSL con
`RUN_POSTGRES_INTEGRATION=true` y PostgreSQL real; 75/75 frontend, build React
correcto y auditorías NuGet (incluidas transitivas) y npm sin vulnerabilidades
reportadas. Los tests backend incluyen los controles de dependencia entre capas.
No se realizó despliegue, prueba visual ni prueba de carga del nuevo límite.
El benchmark anterior corresponde al commit previo a estas protecciones.

Verificación adicional el 2026-12-06: `scripts/verify-local-http.py` contra Kestrel
Release devolvió 413 para cuerpos mayores de 1 MiB tanto con Content-Length como
con transferencia chunked. Ráfaga de 150 solicitudes con cinco clientes:
118 respuestas 200 y 32 respuestas 429, todas estas con Retry-After. Los dos
consumos previos de la cuota anónima explican los 118 permisos restantes.
No hubo conexiones a la base: se probaron proveedores públicos y rechazo de cuerpos.
Repetir en la copia WSL con `dotnet publish backend/TournamentManager.Api -c Release
-o published-check` y `python3 scripts/verify-local-http.py`.

Referencias:
- https://learn.microsoft.com/aspnet/core/performance/rate-limit?view=aspnetcore-10.0
- https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0
