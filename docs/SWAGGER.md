# Swagger UI local

Mejora acordada para después de los slices 00–15. No incorpora nuevas reglas de torneos ni cambios de persistencia.

## Abrir

Ejecutar la API con `ASPNETCORE_ENVIRONMENT=Development` y abrir `http://localhost:5080/swagger`. El perfil de desarrollo existente usa ese puerto. La interfaz y sus assets se sirven desde la propia API mediante Swashbuckle.AspNetCore.SwaggerUI 11.0.1; no depende de un CDN. Consume el documento existente `/openapi/v1.json` de Microsoft.AspNetCore.OpenApi, sin agregar otro generador.

Swagger UI, sus assets y OpenAPI no se registran fuera de Development. El frontend Vite sigue siendo independiente: abrir Swagger en el puerto de la API, no en el de Vite.

## Probar endpoints

1. Abrir una operación, seleccionar «Try it out» y completar sus parámetros o cuerpo.
2. Para iniciar sesión, ejecutar `POST /api/auth/login` con una cuenta local existente. El navegador recibe la cookie HttpOnly; no se pega un bearer token ni una cookie en Swagger.
3. Las siguientes llamadas al mismo origen usan esa sesión. Los roles actuales siguen comprobándose en el servidor; Swagger no concede permisos.
4. Para cada POST/PUT/PATCH/DELETE, el interceptor obtiene un token nuevo de `/api/auth/csrf` y agrega `X-CSRF-TOKEN`. Esto también cubre login y logout y evita reutilizar tokens de una identidad anterior. No se almacena el token ni autorización en localStorage.
5. Ejecutar `POST /api/auth/logout` para salir. Las escrituras tienen efectos reales en la base local, igual que desde React.

La interfaz admite únicamente peticiones al mismo origen y no envía el documento a un validador externo. El backend conserva los filtros CSRF y políticas de autorización existentes.

## Verificación

Verificado el 2026-12-03:

- Restore con auditoría NuGet y suite backend completa: 131/131 tests aprobados en WSL Ubuntu con PostgreSQL real. Incluye 8 casos de documentación en Development/Production/Staging, con conexión inaccesible para demostrar que servir UI/OpenAPI no depende de PostgreSQL.
- Frontend: 60/60 tests y build aprobados. No hay cambios funcionales en React.
- Auditorías NuGet (incluidas transitivas) y npm: sin vulnerabilidades reportadas. Verificación de capas aprobada.
- Navegador contra API local en puerto alternativo 5081: UI/OpenAPI cargados; login 204, perfil 200, logout 204 y perfil posterior 401. El interceptor obtiene CSRF automáticamente tanto antes como después del cambio de identidad.
- No se modifica el esquema ni se requiere migración. Backend nativo Windows no ejecutado por Smart App Control; validado en WSL. CI del PR pendiente.

La interfaz presenta el contrato OpenAPI existente: algunos endpoints Minimal API todavía describen respuestas genéricas y pueden mostrar «Undocumented» para códigos válidos como 204/401. Eso no altera el código HTTP ni los controles del endpoint; completar todos los esquemas de respuesta queda fuera de esta instalación de UI.

Referencias: [integración oficial de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/using-openapi-documents?view=aspnetcore-10.0), [paquete Swagger UI](https://www.nuget.org/packages/Swashbuckle.AspNetCore.SwaggerUI/11.0.1).
