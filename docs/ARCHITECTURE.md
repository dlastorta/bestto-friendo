# Arquitectura — Tournament Manager

Slices 25–27. ThirdTimeEvent guarda operaciones inmutables en third_time_entries con la misma versión optimista que las revisiones. EF carga ambos historiales con consultas separadas en una misma instantánea. El dominio reconstruye saldos en centavos, grupos vigentes y sugerencias. El cliente presenta la respuesta sin persistir totales ni alterar TournamentLedger.

Slice 22: `ThirdTimeEvent` conserva revisiones inmutables de evento e invitados,
sin referencias a cuentas de invitados ni modificaciones deportivas/financieras.
Application autoriza al organizador propietario antes de consultar; Infrastructure
guarda revisión y versión en una transacción y protege escrituras con un bloqueo
compartido en el registro central del módulo. `ThirdTimeEnabled` es independiente
de Finanzas; ambas habilitaciones comparten la versión del cliente y su historial
identifica el módulo. React consume estado vigente e historial privados y retira
datos al perder acceso. Ver [Slice 22](slices/22-TERCER-TIEMPO.md).

Protección de consumo: admisión global y concurrencia antes de validar cookies;
límites por identidad después de autenticación y antes de autorización/endpoints.
Kestrel limita cuerpos a 1 MiB. ForwardedHeaders solo confía en proxies explícitos.
Todo reside en API, con contadores por proceso y sin nuevas dependencias.
Ver [configuración y límites operativos](ABUSE_PROTECTION.md).

Estado: Slices 18–19 (clientes independientes y finanzas manuales), sobre seguridad de cuentas del Slice 17. La separación estricta de proyectos se mantiene desde el bootstrap.

Clientes: una base PostgreSQL por cliente, seleccionada por host registrado antes
de autenticar. El directorio y las habilitaciones siempre usan la conexión inicial
`TournamentDb`; los puertos de catálogo, cuentas, mazos y torneos usan la conexión
del cliente resuelto. Un único modelo/migraciones EF mantiene el mismo esquema en
todas las bases; las tablas de plataforma de bases secundarias no se consultan.
No hay filtros por cliente que puedan omitirse en consultas deportivas. La cookie
incluye `client-id`, también en el flujo externo Google, y las URLs de email salen
del origen registrado. La configuración debe conservar la base asignada; una
conexión cuyo nombre de base no coincide se rechaza. `CurrentClient` falla
cerrado: sin selección explícita no se abre ninguna base. La tabla de hosts se
mantiene en memoria (`ClientRouteTable`) para que hosts desconocidos no consulten
el directorio; los health checks usan la base de plataforma sin resolver host.
Las migraciones usan `TournamentDbContextFactory`, independiente del scope HTTP,
con `ConnectionStrings__TournamentDb` obligatorio para elegir la base explícitamente.

Finanzas: `TournamentLedger` mantiene movimientos y anulaciones; los saldos se
derivan sin modificar entidades deportivas. Application autoriza al organizador
propietario y coordina puertos específicos. Infrastructure controla versiones EF
y mantiene un bloqueo compartido en la fila central del cliente durante cada
escritura: deshabilitar el módulo espera los commits admitidos y bloquea los
siguientes. No se promete una transacción distribuida; la escritura financiera
es atómica en la base del cliente y la habilitación se usa como exclusión mutua.
Ver [operación y alta de clientes](slices/18-CLIENTES-MODULOS.md) y
[contratos de finanzas](slices/19-FINANZAS.md).

Slice 20: las revisiones de presupuesto pertenecen al ledger y comparten su versión
optimista. Domain calcula el precio sugerido en decimal, con redondeo hacia arriba;
Application autoriza y coordina la aplicación explícita. La revisión de aplicación
registra actor, fecha y precios anterior/nuevo sin crear un movimiento. EF persiste
revisiones/categorías en tablas propias; React muestra la sugerencia devuelta por
la API, sin duplicar la fórmula. Una consulta única carga ledger, movimientos y
presupuestos coherentemente. Ver [Slice 20](slices/20-PRESUPUESTOS.md).

## Decisiones

Slice 21: metadatos de comprobantes en Domain, lectura acotada y validación de
archivos en Application, contenido bytea separado en Infrastructure. Un commit
persiste archivo/revisión junto con la versión optimista del ledger. La vista de
finanzas carga solo metadatos. Descargas privadas como attachment; una excepción
de límite de cuerpo solo para el endpoint binario conserva los límites del resto
de la API. Ver [Slice 21](slices/21-COMPROBANTES.md).

- **Monorepo:** `backend/`, `frontend/`, `docs/`, `scripts/`.
- **Backend:** ASP.NET Core 10 Minimal API, con proyectos separados `Domain`, `Application`, `Infrastructure`, `Api` y `Tests` para forzar límites de dependencias.
- **Frontend:** React 19 + TypeScript + Vite 8, test de componentes con Vitest + Testing Library.
- **Base de datos:** PostgreSQL (desarrollo vía Compose) + EF Core 10, proveedor Npgsql 10. Implementación exclusivamente dentro de `TournamentManager.Infrastructure`.
- **Contratos:** API bajo `/api`; OpenAPI JSON en `/openapi/v1.json` en desarrollo.
- **Desarrollo local:** Vite en `http://localhost:5173` con proxy `/api` hacia API en `http://localhost:5080`. Se evita configuración CORS redundante en este flujo.
- **Verificación de salud:** `/api/health/live` no depende de DB y `/api/health/ready` consulta conectividad real a PostgreSQL.
- **Migraciones:** `InitialBaseline` no contiene tablas: es el punto de inicio de EF Core para esquemas que lleguen en slices futuros. Ejecutar `dotnet tool run dotnet-ef database update --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api`. El startup API conserva una referencia `Microsoft.EntityFrameworkCore.Design` **solo** para la herramienta; el código de la API no usa EF.
- **Configuración:** conexión de desarrollo en `appsettings.Development.json`, reemplazable con `ConnectionStrings__TournamentDb` en otros entornos.

## Separación estricta de capas

```text
API (endpoints HTTP, composition root)
 |  \
 |   \---> Infrastructure (EF Core, PostgreSQL, migraciones, adaptadores)
 v                |                  |
Application <-----+                  |
 |                                   |
 v                                   v
Domain <-----------------------------+
```

- `Domain` no referencia ningún proyecto interno ni bibliotecas de persistencia. Sus invariantes no conocen EF Core, ASP.NET, ni PostgreSQL.
- `Application` referencia solamente `Domain`. Los casos de uso consumen **puertos** (interfaces) propios; no exponen tipos EF ni devuelven `IQueryable`.
- `Infrastructure` implementa esos puertos y referencia `Application`/`Domain`. Aquí viven `DbContext`, `DbSet`, configuraciones Fluent API, migraciones, consultas y commits.
- `Api` transforma HTTP en llamadas a Application; importa `Infrastructure` **únicamente** para registrar adaptadores en `Program.cs`/composition root. Ningún endpoint consulta EF directamente.
- La prueba de estructura verifica project references y prohíbe APIs de EF fuera de infraestructura y tooling. Los tests de arquitectura verifican referencias compiladas cuando se puede ejecutar .NET.

Esta separación convive con *Vertical Slice Architecture*: una feature puede abarcar un endpoint API, caso de uso Application, reglas Domain y adaptador Infrastructure, sin importar el código de una capa superior o de una implementación concreta.

**Repository y Unit of Work:** `DbSet` y `DbContext` ya realizan gran parte de esas tareas dentro de Infrastructure. No se aceptan como contratos en Application; tampoco se exige un `IRepository<T>` genérico. Se definen puertos específicos (ej. `IDeckReader`) al implementar el primer caso de uso que los necesite. Si luego una operación necesita una transacción de varias escrituras, se define una abstracción acotada para el commit y se implementa con EF dentro de infraestructura. `SaveChangesAsync` nunca en casos de uso.

**Ejemplo ya implementado en Slice 00:** `/api/health/ready` recibe `IDatabaseReadinessProbe` (puerto en `Application`). `PostgresReadinessProbe` en `Infrastructure` usa `TournamentDbContext` para consultar la conexión. Los endpoints no importan EF.

## Estilo por slices

Cuando existan features, agrupar cada caso de uso por capacidad de negocio **dentro de su proyecto/límite** (endpoint en API, handler en Application, reglas en Domain y adapter en Infrastructure). Extraer objetos y servicios compartidos solo cuando haya reutilización real o una regla transversal confirmada.

No existe `IRepository<T>`, bus de mensajes ni abstracción de scoring/pairing todavía. Agregarlos solo en el slice que los necesite; las interfaces de persistencia deben representar necesidades de Application, no EF Core.

## Pruebas

- La suite .NET utiliza `WebApplicationFactory` para validar la API en memoria; el test de liveness no requiere PostgreSQL. También prueba readiness con un puerto falso, sin EF.
- La suite React valida el render de la pantalla y el estado de la API simulando respuestas HTTP.
- Prueba manual de readiness: con Compose en ejecución devuelve 200; sin conexión devuelve 503.

## Implementación en Slice 01

- `Domain/Games`: `Game` es agregado de `GameFaction`. Expone `EnsureValidFactionSelection`, validación pura para el futuro uso de mazos. No conoce EF.
- `Application/Features/Games`: casos de uso Create/List/Get y puerto `IGameCatalog` con métodos puntuales, sin tipos EF ni `IQueryable`. El puerto es un contrato de aplicación, no un `IRepository<T>` genérico.
- `Infrastructure/Games/EfGameCatalog`: consultas y comandos con EF; captura violación de índice único de PostgreSQL para devolver conflicto de dominio. `TournamentDbContext` configura tablas, relaciones e índices con Fluent API.
- `Api/Features/Games`: endpoints HTTP sin referencia a Infrastructure. `Program.cs` compone handlers + adaptadores.
- `frontend/src/features/games`: formulario y catálogo consumiendo `/api/games`, sin replicar reglas de negocio como autoridad.

La migración `AddGamesCatalog` crea `games` y `game_factions`. El índice de nombre normalizado evita carreras de duplicación entre requests. El agregado valida cardinalidad y pertenencia de facciones, todavía no se asignan a mazos porque no existen hasta Slice 03.

**Evolución en Slice 02:** consultar juegos sigue siendo público; crearlos exige sesión, `CatalogAdmin` y CSRF. La versión sigue siendo local mientras se completan los flujos de cuenta y la configuración operativa de seguridad.

## Implementación en Slice 02

- `Domain/Players/Player`: perfil con identidad propia y cuenta asociada; valida el nombre visible sin conocer credenciales, HTTP o persistencia.
- `Application/Features/Identity`: contratos `IAccountAccess`, `IPlayerProfiles`, `ICurrentAccount`, registro y consulta/edición del perfil autenticado. No se recibe un ID de dueño desde el cuerpo HTTP.
- `Infrastructure/Identity`: ASP.NET Core Identity con `UserManager`/`SignInManager` para credenciales, normalización, hash y lockout. Cuenta y perfil se registran en una transacción. `TournamentDbContext` deriva de `IdentityDbContext`; toda la persistencia de Identity permanece aquí.
- La migración `AddPlayerIdentity` agrega tablas de Identity, perfiles e índice único de email. Siembra solo el rol `CatalogAdmin`, sin usuarios ni credenciales. El operador lo asigna mediante `scripts/grant-catalog-admin.sql`.
- `Api/Features/Identity`: cookies, CSRF y traducción de respuestas. `CurrentAccount` extrae la identidad de la sesión. La cookie se valida consultando existencia, email confirmado, sello de seguridad y permisos actuales en cada petición. El bloqueo temporal impide nuevos ingresos, también por Google, y conserva las sesiones válidas. Para credenciales rechazadas antes de comprobar la contraseña se verifica un hash ficticio de Identity dentro de AccountAccess. `Program.cs` configura autenticación, política `ManageCatalog` y límite de intentos por IP.
- React presenta registro/login/logout/perfil y oculta la creación de juegos sin permiso. El backend vuelve a autorizar cada escritura; ocultar controles no sustituye autorización.
- No se almacenan credenciales ni tokens de sesión en localStorage. La cookie es HttpOnly y el token CSRF se obtiene antes de escribir, con `credentials: same-origin`.

Ver contratos, límites de sesión, asignación del administrador y pruebas en [`slices/02-IDENTIDAD.md`](slices/02-IDENTIDAD.md). Google es mejora futura; no se introduce OAuth ni vinculación de cuentas ahora.

## Implementación en Slice 03

- `Domain/Decks`: agregado `Deck` con revisiones inmutables de nombre, lista literal y facciones; reutiliza las invariantes de `Game`. Sin parsing de cartas.
- `Application/Features/Decks`: `DeckLibraryHandler` resuelve el propietario desde `ICurrentAccount` y `IPlayerProfiles`; `IDeckLibrary` consulta siempre por dueño. No hay bypass administrativo.
- `Infrastructure/Decks`: consultas y commits EF. `Version` es token de concurrencia; `SaveChangesAsync` confirma revisión y cabecera en la misma transacción. Un conflicto no modifica el historial.
- API autenticada bajo `/api/decks`, CSRF en escrituras, `404` indistinguible entre ajeno/inexistente y respuestas privadas sin caché.
- React desmonta el estado privado al cambiar sesión; permite crear/editar/archivar y consultar revisiones. Las listas se muestran como texto escapado, nunca HTML.

Ver [contratos y verificación](slices/03-BIBLIOTECA.md).

## Fuera de alcance de este slice

Invitados, formatos avanzados, clasificación/desempates, asignación de byes, estadísticas, publicación y Elo. Ver `docs/ROADMAP.md`. La edición de juegos existentes requiere definir una política de impacto sobre referencias históricas y queda postergada.

## Implementación en Slice 08

- `TournamentMatch` valida estado, jugadores distintos y ocupación de ronda. Sus resultados son revisiones inmutables (`MatchResultRevision`) con tipo, resultado, motivo, actor y fecha; `CurrentResult` selecciona la última. Los puntos se calculan con `FrozenTournamentRules`, nunca con la configuración fuente.
- `TournamentMatchesHandler` verifica sesión, rol y propiedad antes de consultar partidas; puertos existentes para torneo/inscripciones y `ITournamentMatches` específico para persistencia. Ninguna entrada permite elegir actor ni puntos.
- Infrastructure confirma creación y `Tournament.MatchesVersion` en una transacción. Ese token serializa creaciones del torneo y evita que lecturas simultáneas acepten el mismo jugador en una ronda, incluso si cambia de lado. Todo futuro flujo de creación (incluido suizo) debe respetar esta protección; no basta consultar antes de insertar.
- Corrección: `TournamentMatch.Version` y clave `(MatchId, Number)` protegen la concurrencia. Conflicto de actualización o revisión duplicada devuelve `409`, con rollback completo. EF y SQL permanecen en Infrastructure.
- Migración `AddManualMatches`: tablas `tournament_matches` / `match_result_revisions` y token `MatchesVersion`. No transforma reglas ni snapshots. El downgrade bloquea pérdida de partidas existentes.
- React incorpora partidas en detalle de torneo en curso, selección de jugadores, resultado, corrección e historial. Ante 401/403 desmonta la vista privada; ante 409 conserva el formulario para recargar explícitamente. Ver [contratos y verificación](slices/08-PARTIDAS.md).

## Implementación en Slice 07

- `Tournament.Start` valida reglas, mínimo de dos participantes y todas las presentaciones; captura `FrozenTournamentRules`, fecha y estado `InProgress`. Puntos, política de bye (incluido máximo) y secuencia de desempates se copian por valor en `tournament_started_rules`, con versión de origen. Las lecturas posteriores y futuros cálculos deben usar `StartedRules`.
- El handler autoriza al organizador propietario y obtiene conteos por puertos. Infrastructure confirma inicio y reglas históricas en un único `SaveChangesAsync`; `Status`, `RulesVersion` y `ParticipationVersion` son tokens de concurrencia. Una inscripción, reemplazo o modificación de reglas concurrente invalida la otra operación sin commits parciales.
- La inscripción conserva una colección de snapshots inmutables, identificados por inscripción y número; la presentación vigente es la última. Reemplazar agrega una fila con actor, fecha y motivo, nunca actualiza la anterior. Historial y contenido siguen siendo exclusivos del jugador.
- `AddTournamentStartAndSubmissionHistory` preserva las presentaciones previas como versión 1. Su downgrade rechaza perder reglas históricas o reemplazos; ver instrucciones operativas en [Slice 07](slices/07-INICIO.md).
- React confirma el inicio con las versiones observadas, muestra reglas históricas y bloquea edición después del inicio. El backend vuelve a validar cada operación. No se versionan fórmulas aún inexistentes: cuando se incorporen, su evolución deberá preservar la semántica de torneos históricos.

## Implementación en Slice 06

- `TournamentRegistration` permite inscripción sin presentación; `TournamentDeckSnapshot` copia revisión y texto literal con facciones en una colección defensiva. La presentación valida dueño, juego, archivo, versión y estado de torneo.
- `TournamentRegistrationsHandler` resuelve siempre el perfil desde sesión. Distingue DTO administrativo (jugador/estado) de presentación privada. El organizador no tiene un bypass al snapshot.
- `ITournamentRegistrations` ofrece consultas específicas y commit; Infrastructure implementa EF. Cada inscripción/presentación modifica `ParticipationVersion` del torneo y se confirma junto con el registro/snapshot en una transacción. Un índice único evita inscripciones duplicadas.
- El enlace aleatorio se habilita explícitamente y solo expone datos mínimos de invitación a una cuenta autenticada. No habilita endpoints administrativos. `RegistrationToken` tiene índice único y control de concurrencia.
- React separa controles administrativos y «Mis inscripciones». La sesión determina sus claves de montaje; todas las escrituras usan CSRF.
- Migración `AddTournamentRegistrations`, snapshots con FK restrictiva a revisión de origen. La lectura privada no reconstruye contenido desde el mazo vivo. Ver [contratos y pruebas](slices/06-INSCRIPCIONES.md).

## Implementación en Slice 05

- `Tournament` controla edición en borrador y versión; `TournamentRules` valida puntos y códigos/duplicados de una secuencia ordenada con copia defensiva.
- `TournamentDraftsHandler` conserva autorización/propiedad y recibe un comando explícito de configuración. Campos faltantes no se convierten silenciosamente en cero o false.
- El puerto existente agrega `SaveAsync`. El adaptador carga reglas y guarda cabecera/configuración en una transacción; `RulesVersion` es token de concurrencia. La creación simultánea de la primera configuración también se traduce a conflicto.
- Migración `AddTournamentRules`, relación opcional 1:1, decimales y array de códigos. No hay reglas por defecto ni EF en capas internas.
- React incorpora editor de reglas en el detalle, con cambios de orden, conflictos conservando formulario y recarga explícita. Los cálculos de clasificación no forman parte de esta feature.

## Implementación en Slice 04

- `Domain/Tournaments/Tournament`: creación de borradores con nombre y referencias válidas, sin HTTP, EF ni reglas anticipadas de torneo.
- `Application/Features/Tournaments`: `TournamentDraftsHandler` verifica rol, resuelve perfil y juego; `ITournamentDrafts` ofrece Add/ListOwned/FindOwned sin tipos de persistencia.
- `Infrastructure/Tournaments/EfTournamentDrafts`: filtros de propiedad en SQL y persistencia; migración `AddTournamentDrafts` con FK restrictivas y rol `TournamentOrganizer` sin cuentas/asignaciones.
- API bajo `/api/tournaments`: política de organizador, CSRF, `404` para ajenos y errores de validación. Ambos roles se reconstruyen al validar cada cookie; no se confía en roles antiguos del ticket.
- Perfil HTTP incorpora `canOrganizeTournaments`. React muestra creación/listado/detalle solo con ese permiso y elimina borradores visibles ante `401` o `403`, reconsultando la sesión. Los componentes privados tienen claves distintas por feature y jugador para desmontarlos correctamente.

Ver [contratos, asignación administrativa y verificación](slices/04-TORNEOS.md).

## Implementación en Slice 09

TournamentStandings calcula puntos y puestos compartidos en Domain. StandingsHandler autoriza organizador propietario con rol vigente o inscripción propia antes de consultar datos. Reutiliza puertos existentes y StartedRules; no persiste acumulados ni modifica el esquema. React muestra la respuesta sin calcular puntuación y retira la tabla antes de recargar. GET /api/tournaments/{id}/standings exige sesión y devuelve no-store. No concede acceso a partidas administrativas ni listas de otros jugadores.

## Slice 10

Domain calcula criterios con fracciones BigInteger normalizadas y comparación exacta. FrozenTournamentRules conserva TieBreakerFormulaVersion: migración 0 para histórico, Capture 1 para nuevos inicios. Application entrega valores aproximados y fracciones exactas, React solo presenta. No nuevas dependencias ni EF fuera de Infrastructure. Ver [detalle](slices/10-DESEMPATES.md).

## Slice 11

TournamentBye representa una asignación inmutable sin rival ni resultado de partida. ITournamentByes persiste asignaciones; el token MatchesVersion coordina atómicamente bye y partida. Índices únicos por torneo/ronda y torneo/jugador. FrozenTournamentRules incorpora ByePolicyVersion (0 históricos, 1 nuevos inicios). Tabla suma puntos antes de calcular desempates, sin incluir el bye en enfrentamientos. React consume datos sin duplicar cálculos. Ver [detalle](slices/11-BYES.md).

## Slice 12

SwissRound calcula pares y bye en Domain y conserva orden, actor, fecha y versiones fuente. RoundProgress valida avance completo. ISwissRounds confirma toda la ronda en Infrastructure con un SaveChanges transaccional. ResultsVersion y MatchesVersion protegen generación frente a cargas/correcciones y asignaciones concurrentes. PairingAlgorithmVersion congela política para nuevos inicios y preserva manuales históricos. El sorteo inicial usa aleatoriedad del servidor; Domain recibe el orden para pruebas reproducibles. React confirma y presenta sin duplicar reglas. Ver [detalle](slices/12-SUIZO.md).

## Slice 13

Tournament controla estados Finished y Correction, con LifecycleVersion como token concurrente junto con versiones de asignaciones/resultados y Status. TournamentLifecycleEvent conserva actor, fecha, motivo y referencias a revisiones de resultados y byes por cierre. No persiste acumulados deportivos.

Regenerar conserva SwissRound por número/revisión; las asignaciones anuladas tienen IsSuperseded y quedan fuera de consultas deportivas mediante filtros EF y de la tabla mediante reglas puras. Los índices únicos de bye solo cubren asignaciones vigentes. EfSwissRounds guarda anulación y nuevas asignaciones dentro de una transacción; un conflicto revierte ambas. Los endpoints de historial son privados del organizador. La migración bloquea rollback si borraría historial del Slice 13.

## Slice 14

PublicationVersion serializa publicación/retiro frente a reapertura, que limpia PublishedAt en el mismo commit. VisibilityVersion protege cambios de consentimiento y reemplazos de snapshot; PublicSnapshotNumber identifica exactamente la presentación autorizada. Migración con defaults privados.

IPublishedTournaments es el puerto para lectura pública consistente. Infrastructure usa RepeatableRead para unir estado de publicación, participantes, consentimientos y resultados sin mezclar momentos distintos; solo consulta texto de snapshots autorizados. Application calcula clasificación con Domain y proyecta DTO público específico. API anónima separada de controles administrativos autenticados/CSRF; no-store. React separa ruta pública por hash de la pantalla privada y presenta texto escapado. No se despliega la API a Internet.

## Slice 15

GameFormat y GameArchetype son entradas de catálogo inmutables por juego, con ámbito opcional de formato. CatalogAdmin crea mediante GameTaxonomyHandler; EF protege nombres duplicados por ámbito, incluyendo NULLS NOT DISTINCT para arquetipos sin formato. No hay edición ni borrado de catálogo en este slice.

DeckClassification valida pertenencia a juego/formato. DeckRevision y TournamentDeckSnapshot copian IDs y nombres, sin reconstruirlos desde referencias vivas. IMetagameSource obtiene datos consistentes en RepeatableRead y proyecta únicamente metadatos autorizados, sin texto de cartas. Domain calcula resultados vigentes y puntos históricos; Application entrega DTO público separado por torneo/formato con cobertura. React presenta tablas y barras de popularidad sin copiar cálculos de dominio.

La migración AddGameTaxonomy conserva históricos sin clasificar. El consentimiento existente sigue ligado al snapshot exacto; reemplazarlo lo invalida. Ver [Slice 15](slices/15-METAJUEGO.md).

## Documentación interactiva después del MVP

La API incorpora Swashbuckle.AspNetCore.SwaggerUI 11.0.1 únicamente como interfaz del documento Microsoft.AspNetCore.OpenApi existente. Program registra UI y OpenAPI dentro de IsDevelopment; no agrega SwaggerGen ni dependencias a las capas internas. Assets locales, validador remoto deshabilitado e interceptor de mismo origen con cookie y token CSRF renovado por escritura. No se modifican autenticación, autorización, persistencia ni reglas deportivas. Ver [Swagger UI](SWAGGER.md).

## Slice 16

`Tournament` contiene revisiones de `PlayoffBracket`, partidas y resultados inmutables. Domain ordena desde la tabla histórica y recibe una permutación del servidor para resolver exclusivamente igualdades residuales. Application genera esa permutación con `RandomNumberGenerator`, autoriza al propietario y usa los puertos existentes; no agrega una abstracción genérica de persistencia.

Infrastructure carga el cuadro y su historial y confirma las mutaciones con `SaveChangesAsync`. `MatchesVersion`, `ResultsVersion` y `LifecycleVersion` coordinan generación, inicio, avance, correcciones y cierre. La migración `AddPlayoffs` agrega tablas independientes del suizo y referencias de cierre a cada revisión de resultado. El downgrade rechaza borrar historia existente.

La lectura pública conserva la transacción RepeatableRead y proyecta únicamente semillas, enfrentamientos y resultados vigentes. Las partidas Top no ingresan a la tabla ni al metajuego suizo. React presenta los contratos, confirma operaciones y retira la vista ante pérdida de acceso. Ver [Slice 16](slices/16-PLAYOFFS.md).

## Slice 17 — Seguridad de cuentas

Application define puertos IAccountRecovery, IAccountEmail e IExternalAccounts, sin Identity ni EF. Infrastructure utiliza UserManager, tokens Data Protection con propósito separado y vencimiento de una hora, MailKit SMTP y transacciones para perfil/vínculos externos. API configura OAuth Google con estado, correlación y PKCE; recibe claims del servidor del proveedor, nunca del cliente. Cookies incluyen SecurityStamp revalidado en cada petición junto con email confirmado y roles. ResetPassword y RemoveLogin invalidan sesiones anteriores. No cambia el esquema: las tablas Identity existentes ya contienen email confirmado, security stamp y logins externos.

Infrastructure selecciona el transporte de IAccountEmail mediante Accounts:EmailProvider. SMTP es el predeterminado. La prueba privada usa Resend por HTTPS con clave exclusiva del servidor. El remitente de prueba admite al titular y el dominio verificado permite una lista privada de organizadores. Ver [configuración de staging](API_STAGING.md#correo-de-prueba-por-https).

Los enlaces de correo usan un origen configurado, no Host del request, y fragmentos que React retira de la URL. La confirmación requiere acción explícita y POST con CSRF, evitando que un escáner de enlaces la consuma. Reenvío y recuperación responden genéricamente. Los fallos de envío se registran sin dirección, enlace ni contenido. Google deshabilitado mientras faltan credenciales. Ver [operación y pruebas](slices/17-SEGURIDAD-CUENTAS.md).

## Navegación de la aplicación

React selecciona la sección por el fragmento de la URL. El detalle privado usa `#torneos/{id}/{sección}`. Los enlaces públicos, de inscripción y de cuenta conservan sus formatos. El panel de cuenta mantiene la sesión entre secciones. Los permisos del menú solo orientan al usuario y la API conserva los controles de acceso. Cambiar de sección desmonta el formulario activo y conserva únicamente los datos guardados.

## Edición del catálogo

`PUT /api/games/{id}` requiere CatalogAdmin, CSRF y la versión vigente. Se envían todas las facciones existentes por ID y las nuevas sin ID. La migración `EditGameFactions` agrega control de versión, desactivación y nombres históricos por revisión de mazo. Para revisiones existentes se toman los nombres del catálogo en el orden de los IDs al migrar.

## Inscripciones sin cuenta

AddTournamentGuests permite players.account_id nulo y registra al organizador en
la inscripción manual. POST /api/tournaments/{id}/guests y POST
/api/tournaments/{id}/guests/{playerId}/deck requieren titularidad, rol, CSRF y
expectedParticipationVersion. El contexto del cliente guarda alta y perfil juntos,
o mazo y snapshot juntos, con control de concurrencia sobre el torneo.
La lista de participantes solo agrega isGuest. El invitado no tiene sesión ni
puede autorizar publicación. El downgrade requiere que no haya perfiles sin cuenta.

GET y PUT sobre `/api/tournaments/{id}/guests/{playerId}/deck` se limitan al organizador propietario y a invitados manuales en borrador. El PUT exige CSRF, motivo y versiones de participación y presentación. La revisión del mazo, el nuevo snapshot y el incremento de participación se guardan juntos. GET devuelve solo la versión vigente sin caché. La lista de inscriptos no incluye datos del mazo.

## Slice 23 — Plan y avance

La migración PlanSwissRounds agrega tres columnas opcionales. La ausencia de plan
preserva el comportamiento anterior. El dominio calcula la sugerencia y valida
el inicio. La API de torneos expone GET `/format-suggestion?players=N`,
PUT `/{id}/format` con versión de reglas y GET `/{id}/start/readiness` para
el propietario. El inicio vuelve a validar versiones y requisitos.

Application guarda primero el resultado y luego solicita la generación con
el número de ronda esperado. Son dos operaciones independientes. La respuesta
incluye generatedRound, nextAction o advanceError según corresponda.
Ante una interrupción entre ambas, consultar partidas y rondas antes de reintentar
solo la generación. Los errores internos incluyen una referencia X-Request-Id.

## Slice 24 — Retiros

Tournament conserva los eventos de retiro y reversión en orden de MatchesVersion.
Cada escritura incrementa esa versión y usa la concurrencia del torneo frente
a cruces, resultados, cierres y playoffs. Infrastructure carga la colección
con el agregado y guarda los eventos nuevos en tournament_withdrawals.
El primer resultado y los retiros asociados comparten SaveChanges. Solo después
del commit se intenta avanzar. RoundProgress comprueba cada ronda con el padrón
vigente para esa ronda. Se calcula la tabla completa antes de filtrar los activos
para cruces y Top. Solo se publica el número de ronda del retiro vigente.

### Recuperación y reenvío

Tras CSRF, límites y autorización, la API devuelve 204 y procesa la solicitud de recuperación o reenvío en OnCompleted dentro del alcance del cliente. El envío tiene un plazo de 30 segundos y no es una cola persistente. Si el proceso se interrumpe hay que volver a solicitar el mensaje. La provisión inicial de cuentas invitadas sigue siendo sincrónica y puede fallar antes de la respuesta. Evitar registrar direcciones, tokens o contenido del mensaje.

### Clasificación y carga rápida de resultados

La tabla privada y la publicación incluyen wins, losses y draws calculados en TournamentStandings. El registro rápido suizo usa la versión devuelta por la API para abrir una corrección auditada desde «Deshacer». Los cruces generados se mantienen.
