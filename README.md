# Bestto Friendo

[Migraciones de Neon antes del despliegue en Render](docs/NEON_MIGRATIONS.md)

[Novedades en español](CHANGELOG.md#español) · [Release notes in English](CHANGELOG.md#english)

Gestión de torneos de juegos de cartas, desde la inscripción hasta los resultados.

Card game tournament management, from registration to final standings.

Para inscribir sin cuenta, aplicá la migración AddTournamentGuests en cada base.
Abrí un borrador en Mis torneos → Inscripciones, indicá un nombre o apodo y
elegí Inscribir invitado. Usá Cargar mazo junto a su nombre antes de iniciar.
Mientras el torneo esté en borrador, elegí **Editar mazo** junto al invitado
para corregir nombre, lista o facciones. Indicá el motivo al guardar.

En **Catálogo → Editar juego**, el administrador puede agregar, renombrar,
desactivar y reactivar facciones, y ajustar los límites de selección.
Aplicá la migración `EditGameFactions` en cada base antes de actualizar la API.

Desde Inicio, elegí una sección en el menú lateral (en celular, **Menú**).
Para gestionar un evento, entrá en **Mis torneos**, abrí el torneo y elegí
**Tercer tiempo**. La plataforma habilita escrituras desde **Administración**.
Para cerrar sesión, entrá en **Mi perfil**.

Slice 22: **Tercer tiempo** permite al organizador propietario crear un evento por
torneo y cargar invitados, respuestas y asistencia manualmente, con historial de
correcciones. Es un módulo independiente habilitado por la plataforma para cada
cliente; deshabilitado conserva consulta. No incluye compras ni reparto todavía.
Aplicar `20261212160021_AddThirdTimeEvents` en todas las bases antes de actualizar.
Ver [alcance, contratos y verificación](docs/slices/22-TERCER-TIEMPO.md).

Slice 21: [comprobantes privados de gastos](docs/slices/21-COMPROBANTES.md), con
historial de reemplazos y descargas del organizador, también en modo solo lectura.

Protección de consumo: [límites de API y configuración de proxy](docs/ABUSE_PROTECTION.md).

Organizador de torneos multijuego, desarrollado por **Vertical Slices** en un monorepo con separación estricta entre **Domain, Application, Infrastructure y API**. El roadmap aprobado contempla biblioteca personal de mazos, snapshot al inscribirse, suizo, desempates ordenados, publicación y metajuego, pero se implementa una funcionalidad por vez.

## Estado — Slices 18 y 19: clientes y finanzas manuales

Slice 20 agrega [presupuestos y precio sugerido](docs/slices/20-PRESUPUESTOS.md):
estimación por categorías y reserva, historial y aplicación explícita del precio
antes del primer movimiento. Aplicar también `AddTournamentBudgets` en cada base.

La aplicación comparte proceso con cuentas y datos independientes por cliente.
La empresa proveedora administra habilitaciones; finanzas deshabilitadas conservan
consulta autorizada. Pagos, exenciones, gastos y anulaciones se registran manualmente,
con moneda/precio congelados al primer movimiento y sobrepagos como crédito.
Ver [alta y operación de clientes](docs/slices/18-CLIENTES-MODULOS.md) y
[finanzas de torneos](docs/slices/19-FINANZAS.md). Aplicar la migración
`AddClientsAndTournamentFinance` antes de ejecutar esta versión.

Implementado en código:

- Backend .NET 10 / ASP.NET Core Minimal API; catálogo para **crear, listar y consultar juegos** con facciones/clanes/colores y cardinalidad mínima/máxima.
- Dominio puro que valida nombres, facciones únicas y pertenencia a un juego. Nada de EF en Domain ni Application.
- Adaptador de persistencia EF Core / PostgreSQL y migración `AddGamesCatalog` en Infrastructure.
- UI React + TypeScript + Vite con formulario y listado que persisten en la API.
- Tests de reglas, endpoints desacoplados y prueba integrada contra PostgreSQL, habilitada en CI.
- Bootstrap anterior: health checks, OpenAPI, Docker Compose, checks arquitectónicos y GitHub Actions.

El Slice 02 agrega registro por email/contraseña, sesión por cookie HttpOnly y perfil propio. Crear juegos requiere el rol `CatalogAdmin`; registrarse no concede ese rol. Las lecturas del catálogo siguen siendo públicas. Ver [contratos, asignación del administrador y límites de seguridad](docs/slices/02-IDENTIDAD.md).

**No desplegar esta versión públicamente sin preparación operativa:** verificación,
recuperación y Google opcional están implementados en Slice 17; la prueba real de
Google sigue pendiente de credenciales. Revisar correo, HTTPS, claves de cookies,
proxies, límites de consumo y provisión/respaldos por cliente antes del despliegue.

El Slice 03 agrega biblioteca privada: crear, consultar, editar y archivar mazos por juego. Cada edición conserva una revisión; la lista es texto libre para mostrar, sin controles de cartas ni cantidades (`N x Nombre de la carta` es solo una sugerencia). Solo el dueño puede acceder, incluidos frente a administradores del catálogo. Aplicar la migración `AddDeckLibrary` con el comando habitual de abajo. Ver [contratos, concurrencia y verificaciones](docs/slices/03-BIBLIOTECA.md).

El Slice 04 permite crear/listar/consultar torneos borrador de un juego válido. Requiere el rol **`TournamentOrganizer`**, separado de `CatalogAdmin` y sin asignación automática al registrarse. Los borradores son privados del creador; no incluyen aún inscripciones ni puntuación. Aplicar `AddTournamentDrafts` y asignar el rol con `scripts/grant-tournament-organizer.sql`. Ver [contratos, permisos y verificaciones](docs/slices/04-TORNEOS.md). Swagger UI queda pendiente para el final; OpenAPI JSON está disponible en desarrollo.

El Slice 05 agrega configuración de puntos por resultado, política de bye y orden de desempates desde el detalle del torneo, solo para el organizador propietario y en borrador. Los torneos quedan inicialmente sin configurar y cada guardado controla la versión para evitar sobrescrituras. Aplicar `AddTournamentRules`. No calcula clasificaciones, fórmulas ni asigna byes todavía. Ver [contratos y verificación](docs/slices/05-REGLAS.md).

El Slice 06 permite compartir un enlace de inscripción, anotarse con una cuenta sin mazo y presentarlo después. Se conserva una copia privada independiente de la biblioteca; solo el jugador ve su lista y el organizador únicamente el estado de presentación. El mazo será obligatorio para iniciar en Slice 07. Aplicar `AddTournamentRegistrations`. Ver [contratos, privacidad y verificaciones](docs/slices/06-INSCRIPCIONES.md).

El Slice 07 permite iniciar al organizador propietario con reglas configuradas, mínimo dos jugadores y todos los mazos presentados. Conserva una copia independiente de las reglas para que cambios futuros no afecten el torneo. Antes del inicio, solo el jugador puede reemplazar su presentación con motivo e historial privado. Aplicar `AddTournamentStartAndSubmissionHistory`. Ver [contratos, migración y verificaciones](docs/slices/07-INICIO.md).

El Slice 08 agrega partidas manuales por ronda y resultados con correcciones auditadas, solo para el organizador propietario. Calcula puntos con las reglas congeladas y preserva todas las versiones. Aplicar `AddManualMatches`. Ver [contratos, alcance y verificaciones](docs/slices/08-PARTIDAS.md).

Documentos: [`AGENTS.md`](AGENTS.md), [`docs/ROADMAP.md`](docs/ROADMAP.md), [`docs/TOURNAMENT_RULES.md`](docs/TOURNAMENT_RULES.md), [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md), [`docs/slices/01-CATALOGO.md`](docs/slices/01-CATALOGO.md).

## Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) actualizado, con runtime .NET/ASP.NET Core **10.0.16 o posterior** (verificado con SDK 10.0.405).
- [Node.js 22.12+](https://nodejs.org/) con npm
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) o Engine + Compose

## Cómo ejecutar localmente

**Desde la carpeta raíz**, en tres terminales:

```sh
# Terminal 1: PostgreSQL

docker compose up -d postgres
```

```sh
# Terminal 2: API (aplicar las migraciones antes de ejecutar)

dotnet restore TournamentManager.slnx
dotnet tool restore
dotnet tool run dotnet-ef database update --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api
dotnet run --project backend/TournamentManager.Api
```

```sh
# Terminal 3: Frontend

cd frontend
npm install
npm run dev
```

Abrir [http://localhost:5173](http://localhost:5173); la API escucha en `http://localhost:5080`. El proxy de Vite reenvía `/api` sin configuración CORS adicional.

**La base no se crea automáticamente al arrancar**: aplicar migraciones explícitamente. `AddGamesCatalog` crea juegos/facciones y `AddPlayerIdentity` agrega cuentas, perfiles y el rol de administrador, sin sembrar credenciales.

## Ejemplo de API

```sh
curl http://localhost:5080/api/games
curl http://localhost:5080/api/health/live
curl http://localhost:5080/api/health/ready
```

| Ruta | Acción | Resultado |
|---|---|---|
| `POST /api/games` | Crea juego con facciones (administrador + CSRF) | `201` + `Location`; `400` inválido; `401` sin sesión; `403` sin permiso; `409` duplicado |
| `GET /api/games` | Lista juegos + facciones | `200` |
| `GET /api/games/{id}` | Consulta juego | `200` o `404` |
| `GET /api/health/live` | Estado API | `200` |
| `GET /api/health/ready` | Estado PostgreSQL | `200` o `503` |
| `GET /openapi/v1.json` | OpenAPI (Development) | `200` |

El identificador de cada facción es un GUID propio del juego. La selección de facciones concretas al crear mazos llegará en el Slice 03. Las reglas avanzadas de afiliación por formato siguen pendientes.

## Arquitectura

- **Domain:** agregados y reglas puras; no sabe qué es EF Core, ASP.NET ni PostgreSQL.
- **Application:** casos de uso y puertos como `IGameCatalog` con operaciones acotadas; no expone `DbContext`, `IQueryable` ni `DbSet`.
- **Infrastructure:** EF, mapeos Fluent API, migraciones e implementaciones de puertos. `SaveChangesAsync` se ejecuta aquí.
- **Api:** endpoints HTTP delgados; se conecta a Infrastructure **solo** en la raíz de composición (`Program.cs`).

No hay repositorio genérico ni Unit of Work artificial. Los tests arquitectónicos y el script de verificación comprueban estos límites.

## Pruebas

```sh
python scripts/verify_structure.py

dotnet test TournamentManager.slnx

cd frontend
npm install
npm test
npm run build
```

La prueba de integración real de PostgreSQL se ejecuta en CI con `RUN_POSTGRES_INTEGRATION=true`, PostgreSQL aislado y migraciones aplicadas. Para replicarla localmente con la base creada, usar:

```sh
# PowerShell
$env:RUN_POSTGRES_INTEGRATION="true"
dotnet test TournamentManager.slnx

# Linux/macOS (alternativa)
RUN_POSTGRES_INTEGRATION=true dotnet test TournamentManager.slnx
```

Sin esa variable, las pruebas `[PostgresFact]`/`[PostgresTheory]` se informan como **omitidas** (no como aprobadas); un resultado sin omisiones es la evidencia de que corrieron contra PostgreSQL.

Si se configura otra base, definir `ConnectionStrings__TournamentDb` para la aplicación. No usar credenciales de Compose fuera de desarrollo.

En este equipo, Windows Smart App Control bloquea la DLL de dominio en los tests nativos. El backend se verifica con Ubuntu 24.04 en WSL y PostgreSQL aislado; el frontend se verifica con Node en Windows. No es necesario desactivar Smart App Control.

## Slice actual

**16 — Playoffs / Top 8:** ampliación opcional del suizo. Swagger continúa separado.

### Política de seguridad de dependencias

La auditoría NuGet está habilitada para paquetes directos y transitivos. Los avisos de severidad alta (`NU1903`) y crítica (`NU1904`) se tratan como errores en `restore` y CI. La API fija `Microsoft.OpenApi` 2.7.5 para evitar la versión transitoria vulnerable.

Si ya descargaste una versión anterior del ZIP, podés aplicar el cambio en tu copia local actualizando `Microsoft.OpenApi`, la herramienta `dotnet-ef` y las propiedades de `Directory.Build.props` como se documenta en el commit de seguridad. No es necesario volver a aplicar las migraciones por estos cambios.

El Slice 09 agrega la tabla por puntos, privada para organizador propietario e inscriptos, con puestos compartidos y recarga desde resultados vigentes. No requiere migración. Ver [contratos y verificaciones](docs/slices/09-TABLA.md).

Slice 10 aplica Buchholz, OMW% y descarte en orden, con comparaciones exactas y exclusión de forfeits. Aplicar AddTieBreakerFormulaVersion; torneos ya iniciados conservan solo puntos. Ver [reglas y pruebas](docs/slices/10-DESEMPATES.md).

## Slice 11 — Byes

El organizador puede asignar byes manuales en torneos iniciados con la política nueva: inscriptos impares, máximo uno por ronda y jugador, sin partida en esa ronda. Se muestran puntos históricos y auditoría. Tabla y desempates incorporan la política confirmada sin rival ficticio. Los torneos anteriores conservan su comportamiento. Ver [contratos y verificaciones](docs/slices/11-BYES.md).

## Slice 12 — Rondas suizas

El organizador genera una ronda completa con confirmación. Primera ronda sorteada, siguientes desde menor puntaje/resistencia, sin revanchas y con bye al peor elegible. No avanza con resultados pendientes. Guarda sorteo y actor/fecha; respeta torneos manuales históricos y evita rondas parciales ante concurrencia. Ver [contratos, límites y pruebas](docs/slices/12-SUIZO.md).

## Slice 13 — Cierre y correcciones

En la vista del torneo, «Revisar cierre» permite confirmar la finalización cuando todas las rondas están completas. «Reabrir para corregir» exige motivo y habilita exclusivamente correcciones de resultados; después se puede finalizar nuevamente, conservando cada cierre.

Antes del primer cierre, «Reemplazar únicamente la última ronda» en rondas suizas requiere motivo y confirmación. Conserva la versión anterior en historial y crea nuevos cruces pendientes a partir de las rondas previas. Nunca modifica rondas automáticamente al corregir. Finalizar no publica ni expone listas privadas. Ver [Slice 13](docs/slices/13-CIERRE.md).

## Slice 14 — Publicar resultados

Después de finalizar, el organizador puede confirmar «Publicar torneo» y compartir el enlace público sin login. «Retirar publicación» lo vuelve inaccesible; reabrir para correcciones también lo retira automáticamente y requiere republicar después del nuevo cierre.

En «Mis inscripciones», cada jugador puede autorizar compartir el nombre y la lista de su presentación, o retirar ese permiso. La biblioteca sigue privada; reemplazar una presentación invalida el permiso anterior. Las listas se muestran literalmente como texto. Ver [contratos y privacidad](docs/slices/14-PUBLICACION.md).

## Slice 15 — Taxonomía y metajuego

Los administradores del catálogo crean formatos y arquetipos por juego. En la biblioteca, cada jugador puede seleccionar formato y arquetipo; la revisión y la presentación conservan su clasificación histórica. No se validan cartas ni se infieren estrategias automáticamente.

La sección pública «Metajuego» permite consultar por juego, formato y torneo. Muestra popularidad de las presentaciones autorizadas, cobertura y resultados/puntos de partidas jugadas según las reglas históricas de cada torneo. No mezcla puntajes entre torneos ni incluye byes, forfeits o rondas anuladas como enfrentamientos. Revocar consentimiento o retirar publicación excluye datos al volver a consultar. Ver [contratos y verificación](docs/slices/15-METAJUEGO.md).

## Swagger UI — Desarrollo local

Con la API en Development, abrir [Swagger UI](http://localhost:5080/swagger). Usa el OpenAPI existente y permite probar endpoints con la sesión por cookie; obtiene un token CSRF nuevo antes de cada escritura. No está disponible en Staging ni Production. Ver [instrucciones y verificaciones](docs/SWAGGER.md).

## Slice 16 — Playoffs / Top 8

Con ocho o más inscriptos y el suizo completo, el organizador puede generar un Top 8 opcional, revisar sus semillas e iniciarlo explícitamente. Los empates residuales se sortean y auditan. Antes del inicio se puede regenerar con motivo; después, el cuadro queda fijo. Cada fase requiere ganadores para avanzar. No hay empate, bye ni tercer puesto.

La final debe tener ganador para cerrar. La publicación muestra campeón, subcampeón y cuadro separados de la tabla suiza; el metajuego sigue contando solo partidas suizas. Aplicar la migración `AddPlayoffs`, que conserva torneos anteriores sin Top y bloquea el downgrade si existe historial de playoffs. Ver [contratos y verificación](docs/slices/16-PLAYOFFS.md).

## Verificación de email, recuperación y Google — Slice 17

Registrar ya no inicia sesión: primero hay que confirmar el email. Las cuentas existentes deben usar «Reenviar verificación»; no se verifican automáticamente. Recuperar contraseña invalida las sesiones anteriores.

Para desarrollo, `docker compose up -d mailpit` abre un buzón local en http://localhost:8025 y SMTP en localhost:1025, ambos solo loopback. No envía correos a Internet. Google se habilita únicamente al configurar su cliente OAuth. Ver [configuración, transición y pruebas](docs/slices/17-SEGURIDAD-CUENTAS.md).

La prueba privada admite [Resend por HTTPS para un único buzón invitado](docs/API_STAGING.md#correo-de-prueba-por-https). Elegir el proveedor no habilita el registro.

## [Slice 23](docs/slices/23-PERMISOS-Y-VALIDACIONES.md)

**ES** · Estimá jugadores al crear el torneo y ajustá las rondas y el Top 8 antes de iniciar.
Generá la primera ronda y confirmá cada resultado. Al completar la ronda se intenta
generar la siguiente. Consultá los cambios en Historial. Aplicá la migración
`PlanSwissRounds` antes de actualizar la API.

**EN** · Enter an estimated player count and adjust Swiss rounds and Top 8 before starting.
Generate the first round and confirm each result. Completing a round triggers an
attempt to pair the next one. Review changes under History. Apply the
`PlanSwissRounds` migration before updating the API.

## [Slice 24 — Retiros por ronda](docs/slices/24-RETIROS.md)

**ES** · En Rondas, abrí Retiros o marcá a quienes se retiran al confirmar el
resultado. El retiro se aplica desde la ronda siguiente. Podés deshacerlo con
motivo antes de generar nuevos cruces, el Top 8 o cerrar el torneo.

**EN** · In Rounds, open Withdrawals or select players when confirming the result.
Withdrawals take effect next round. Record a reason to undo a withdrawal before
creating the next round, generating the Top 8 bracket or closing the tournament.

### Tercer tiempo · Shared expenses

[Compras, reparto y saldos](docs/slices/25-27-TERCER-TIEMPO.md). El organizador registra compras, elige grupos y registra transferencias parciales desde Tercer tiempo.

Organizers can split purchases across attendees or fixed groups, review balances and record partial repayments. No money moves through the app.

### Resultados suizos · Swiss results

Elegí al ganador o tocá Empate para guardar. Para combinar el resultado con un retiro, activá «Resultado con retiro» antes de elegir. «Deshacer» permite corregir con motivo. El récord V-D-E incluye los byes como victorias y los forfeits como victoria y derrota.

Select a winner or draw to save. Use the withdrawal option before reporting a result to record both together. Undo opens an audited correction. Byes count as wins and forfeits as a win and a loss.
