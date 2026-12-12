# Slice 18 — Clientes y módulos

Confirmado el 2026-12-07: aplicación compartida, datos y cuentas independientes
por cliente; solo la empresa proveedora habilita módulos. Datos existentes quedan
en el cliente inicial, sin cambiar IDs, historial ni consentimiento. Gastos
deshabilitado conserva consulta de solo lectura para el organizador autorizado.

Diseño: una base PostgreSQL por cliente en la misma instancia, catálogo central
de clientes/módulos, resolución por host registrado y conexión configurada en
servidor. No se aceptan cadenas de conexión ni privilegios desde el navegador.
Las bases se crean/migran operativamente antes de dar de alta un cliente.
Las cookies se vinculan al cliente además de la validación vigente de cuenta.
El administrador de plataforma opera desde el cliente inicial; no recibe acceso
automático a mazos o finanzas de otros clientes.

Aceptación: registro y login del mismo email en clientes distintos independientes;
IDs, invitaciones y cookies de otro cliente no dan acceso; host desconocido falla
cerrado; permisos de plataforma separados de roles del cliente; habilitación con
actor/fecha/versiones e historial; frontend y API respetan módulo en solo lectura.
Migraciones versionadas y pruebas PostgreSQL reales.

No incluye facturación SaaS, pagos electrónicos, autoservicio de alta de clientes,
dominios automáticos ni administración indiscriminada de datos ajenos.

## Operación

Aplicar `20261207042241_AddClientsAndTournamentFinance` en la base existente.
La herramienta EF usa una fábrica de diseño que exige la variable de entorno
`ConnectionStrings__TournamentDb`; no infiere el cliente ni usa una base por defecto.
Esto permite migrar cada base sin relajar la selección obligatoria en runtime.
Solo agrega tablas; no mueve ni reidentifica cuentas, torneos o snapshots.
El cliente inicial tiene ID `c77f81d4-a54a-49cd-8cd3-cbe1b8c59901`, usa
`ConnectionStrings: TournamentDb` y el origen `Accounts:PublicBaseUrl`.
La fila inicial se crea con finanzas deshabilitadas; cookies anteriores sin
`client-id` siguen siendo válidas exclusivamente en ese cliente.

La empresa proveedora configura `Platform__AdministratorAccountIds__0` (y los
índices siguientes) con IDs de cuentas verificadas de la base inicial. Se pueden
consultar operativamente en `AspNetUsers`; no usar el ID del perfil `players`.
Sin esa configuración no hay administradores de plataforma. Ni `CatalogAdmin`
ni `TournamentOrganizer` habilitan módulos. No registrar secretos en Git.

Para cada cliente:

1. Crear una base PostgreSQL independiente y vacía, con nombre único y credenciales
   dedicadas. Respaldar y operar cada base por separado. La aplicación no necesita
   permiso `CREATEDB`; la provisión es tarea del operador.
2. Aplicar todas las migraciones apuntando temporalmente `ConnectionStrings__TournamentDb`
   a esa nueva base **solo para el proceso de migración**:

   ```sh
   dotnet tool run dotnet-ef database update --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api
   ```

3. Configurar en el servidor `ConnectionStrings__Client_empresa` con la conexión
   nueva. Conservar `TournamentDb` apuntando a la base inicial al ejecutar la API.
4. Preparar DNS/TLS y proxy del origen del cliente hacia la misma aplicación.
   Conservar el host original, no confiar en cabeceras de proxy no configuradas.
   En Development se admite HTTP loopback o `*.localhost`; en otros entornos HTTPS.
5. Desde la cuenta de plataforma en el origen inicial, completar nombre, origen
   y clave `Client_empresa` en Administración de clientes. La API comprueba que
   la base esté migrada y sin cuentas/juegos/torneos, y evita reutilizar conexiones
   o nombres de base. El navegador nunca envía contraseñas de PostgreSQL.
6. Registrar cuentas en el origen del cliente y asignar roles mediante los scripts
   existentes, conectados **a su base**. Los roles no se copian del cliente inicial.
   Habilitar finanzas desde el panel de plataforma si corresponde.

No cambiar una conexión registrada para dirigirla a otra base. Las migraciones
posteriores deben aplicarse a cada base antes de actualizar el proceso compartido.
Google sigue siendo opcional: si se habilita, registrar el callback de cada origen
en el proveedor. La verificación externa de Google continúa pendiente de credenciales.
La caída del directorio central impide resolver clientes secundarios; no hay fallback
a datos del cliente inicial.

### Resolución de hosts y fallas cerradas

- Cada instancia guarda en memoria la tabla completa host → cliente y la relee como
  máximo una vez por minuto (una sola lectura concurrente) o inmediatamente después
  de dar de alta un cliente desde esa instancia. Un host desconocido responde 404
  sin consultar la base, por lo que cabeceras `Host` arbitrarias no generan carga
  sobre el directorio. En despliegues con varias instancias, un cliente nuevo puede
  tardar hasta un minuto en resolverse en las demás.
- `AllowedHosts` puede seguir en `*` porque los hosts válidos se definen en el
  directorio; el proxy debe conservar el `Host` original (no se procesa
  `X-Forwarded-Host`).
- `/api/health/*` no depende del host: las sondas por IP consultan la base de
  plataforma, sin identidad.
- `CurrentClient` empieza sin cliente. Cualquier código fuera de HTTP (tareas,
  herramientas, fixtures) debe llamar `Select` explícitamente; si no, abrir la base
  falla con `ClientNotSelectedException` en vez de usar la base inicial.

## Contratos y pruebas

`GET /api/client` requiere sesión. `/api/platform/clients` admite GET/POST y
`PUT /api/platform/clients/{id}/finance` recibe `enabled` y `expectedVersion`.
Solo operadores de plataforma en el origen inicial; escrituras requieren CSRF.
Los conflictos devuelven 409, permisos insuficientes 403 y hosts desconocidos 404.

La integración requiere `RUN_POSTGRES_INTEGRATION=true`, la conexión inicial
migrada y `CLIENT_ISOLATION_CONNECTION` apuntando a una **segunda base descartable
vacía por ejecución**. La prueba aplica migraciones en esa segunda base y conserva
sus datos ficticios para diagnóstico; no usar bases reales. En CI el PostgreSQL
efímero permite crearla; localmente el operador debe crearla si el usuario de
pruebas carece de `CREATEDB`. Ejecutar `dotnet test TournamentManager.slnx` con
ambas conexiones configuradas.

Requisito de seguridad: runtime .NET/ASP.NET Core 10.0.16 o posterior y paquetes
Microsoft 10.0.16. Corrigen los avisos
[GHSA-fq9x-gv3c-8fxr](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr) (alta) y
[GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) (moderada).
Actualizar también el runtime del host; actualizar solo NuGet no parchea una
instalación compartida de ASP.NET Core anterior.
