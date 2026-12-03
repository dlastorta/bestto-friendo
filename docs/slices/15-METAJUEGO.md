# Slice 15 — Taxonomía y metajuego básico

Estado: implementación y verificación. Decisiones de clasificación, privacidad y rendimiento confirmadas por el usuario.

## Objetivo del roadmap

Clasificación manual por juego o formato, gráficos de popularidad por inscripciones y rendimiento por partidas efectivamente jugadas. Filtrar por juego, formato y torneo; preservar snapshots y privacidad.

## Decisiones confirmadas

1. Gestión de formatos y arquetipos por CatalogAdmin; selección de un arquetipo opcional por el jugador y copia histórica al presentar el mazo. Sin clasificación automática ni edición de listas ajenas.
2. Estadísticas públicas limitadas a torneos publicados y presentaciones con consentimiento vigente, con cobertura explícita. Retiro y revocación excluyen datos de consultas posteriores.

## Rendimiento confirmado

Victorias, empates, derrotas y puntos obtenidos según las reglas históricas, separados por torneo. No se calcula porcentaje de victorias ni se asigna media victoria por empate. No mezclar puntajes entre torneos con sistemas distintos.

Se computan resultados vigentes de partidas Played no anuladas. Byes, forfeits, pendientes y rondas reemplazadas quedan fuera del rendimiento de enfrentamientos, sin cambiar su efecto deportivo en la clasificación del torneo. Un espejo de arquetipos cuenta desde ambos participantes: una victoria y una derrota, o dos empates. Un participante autorizado puede computar su resultado ante un rival privado sin revelar la clasificación del rival. Sin partidas: «Sin datos».

Popularidad: inscripciones autorizadas de cada arquetipo / inscripciones autorizadas del mismo torneo y formato. Presentaciones sin arquetipo integran «Sin clasificar»; formatos no informados se mantienen separados como «Sin formato». El reporte indica cobertura y exclusiones por privacidad del torneo completo; los filtros no revelan clasificaciones privadas. No se infieren categorías retrospectivamente.

## Puntos técnicos identificados

- Catálogo inmutable de formatos y arquetipos por juego: creación y consulta, sin renombrado/borrado en este slice. Un arquetipo puede abarcar todo el juego o un formato específico. Nombres únicos por ámbito, incluyendo el ámbito sin formato.
- El formato es metadato opcional del mazo presentado, no una regla de legalidad ni una fase deportiva del torneo. El reporte separa formatos y torneos incluso al consultar todos.
- DeckRevision y TournamentDeckSnapshot conservan metadatos históricos: la clasificación no debe reconstruirse desde la biblioteca viva ni asignarse retrospectivamente a torneos existentes.
- Mantener puertos específicos en Application, consultas y transacciones en Infrastructure, cálculos puros en Domain y presentación en React.
- La consulta estadística debe observar coherentemente publicación, consentimiento, snapshots y resultados vigentes. No necesita leer el texto de listas privadas.
- Origen de clasificación: declaración del jugador. Las revisiones privadas y snapshots conservan autoría mediante su dueño/actor existente; no hay correcciones administrativas de categorías.

## Contratos y persistencia

- GET /api/games/{gameId}/taxonomy: catálogo público.
- POST /api/games/{gameId}/taxonomy/formats: nombre; CatalogAdmin vigente y CSRF.
- POST /api/games/{gameId}/taxonomy/archetypes: nombre y formatId opcional; mismo permiso. Formato de otro juego rechazado.
- CreateDeck/EditDeck agregan formatId/archetypeId opcionales. La edición conserva revisiones anteriores; una nueva revisión copia nombres e IDs del catálogo validado. La presentación copia esos valores de la revisión seleccionada.
- GET /api/public/metagame?gameId=...&formatId=...&tournamentId=...: juego obligatorio, filtros opcionales. Solo torneos Finished publicados, respuesta no-store; inexistentes/privados no revelan datos.
- IMetagameSource lee publicación, consentimiento, metadatos históricos y resultados dentro de RepeatableRead. Nunca carga texto de cartas ni consulta la biblioteca viva para el reporte. Domain calcula y React presenta.
- Migración AddGameTaxonomy: nuevas tablas y campos nullable en revisiones/snapshots. Históricos permanecen sin clasificar; no cambia consentimiento ni reglas deportivas.

## Límites

El consentimiento de publicación incluye clasificación estadística y se explica al jugador. Revocar o retirar publicación excluye nuevas consultas; no puede retirar copias ya obtenidas por terceros. No hay estadísticas de torneos privados, reclasificación de snapshots iniciados, detección automática, Elo, importadores ni legalidad de cartas. Swagger y Google continúan pendientes.

## Verificación

Verificado el 2026-12-03. Base: main d20dd6a, con Slice 14 integrado mediante PR #15. Rama: codex/slice-15-metagame.

- `dotnet restore TournamentManager.slnx -p:NuGetAuditMode=all` y `dotnet test TournamentManager.slnx --no-restore`: 123/123 tests aprobados en WSL Ubuntu con `RUN_POSTGRES_INTEGRATION=true` y PostgreSQL real. Incluye permisos, CSRF, revocación de rol, consentimiento, snapshots, correcciones, espejos y exclusión de pendientes/rondas anuladas.
- Migración aplicada con `dotnet tool run dotnet-ef database update --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api`; `migrations has-pending-model-changes` sin cambios pendientes.
- `npm ci`, `npm test -- --run` (60/60) y `npm run build` aprobados.
- `dotnet list TournamentManager.slnx package --vulnerable --include-transitive` y `npm audit --audit-level=high`: sin vulnerabilidades reportadas. Sin nuevas dependencias.
- `python3 scripts/verify_structure.py`: límites de capas aprobados.
- Navegador local: torneo publicado sin consentimiento muestra cobertura 0/2; autorizar el snapshot Control/Estándar muestra cobertura 1/2, un empate y un punto histórico, aunque la biblioteca ya había cambiado. Filtro de formato y barra de popularidad verificados; revocar vuelve a cobertura 0/2 sin categorías.

Limitaciones: backend nativo Windows no ejecutado (Smart App Control); validado en WSL. Rollback de migración y pruebas de carga no ejecutados; el rollback elimina catálogo y metadatos de este slice, por lo que no debe usarse sobre datos que deban conservarse. CI del PR pendiente. Reporte sin paginación en este MVP, con consultas por torneo; revisar carga antes de ampliar el volumen o desplegar. No se despliega la API a Internet.
