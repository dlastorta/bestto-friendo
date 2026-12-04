# Slice 16 — Playoffs / Top 8

Alcance confirmado el 2026-12-03: Top 8 opcional después de al menos una ronda suiza completa, mínimo ocho inscriptos. Eliminación directa sin tercer puesto; cuartos 1–8, 4–5, 2–7, 3–6, semifinales entre ganadores consecutivos y final. No se reordena el cuadro.

La clasificación usa puntos y desempates congelados. Toda igualdad residual se resuelve exclusivamente para las semillas mediante un sorteo del servidor; se conserva el orden completo, posiciones originales, actor, fecha, versión de algoritmo y versiones de asignaciones/resultados fuente. La tabla suiza conserva sus puestos compartidos.

Solo el organizador propietario con rol vigente puede generar, regenerar, iniciar, avanzar y cargar resultados. Todas las escrituras requieren CSRF y versiones esperadas. Generar detiene nuevas asignaciones suizas. Antes del inicio explícito del Top se permite corregir el suizo y regenerar el cuadro con motivo, preservando todas las versiones. Iniciar exige que la versión fuente siga vigente. Después del inicio las correcciones suizas no cambian el cuadro.

Cada fase exige ganador en todas sus partidas antes de generar la siguiente. Se admite jugada o forfeit, nunca empate ni bye. Corregir exige motivo. Un ganador solo puede cambiar mientras no se haya generado la fase siguiente; las correcciones que conservan ganador mantienen trazabilidad. No se generan fases tras el primer cierre.

El cierre exige suizo completo y, cuando existe Top, final con ganador. Reabrir mantiene el cuadro y retira publicación como antes. Cada cierre referencia las revisiones exactas de resultados de ambas fases. Campeón y subcampeón se muestran separados de la clasificación suiza; no se inventan desempates entre eliminados en la misma fase. Partidas de playoffs no alteran puntos/resistencia del suizo ni sus estadísticas de metajuego existentes, que se identifican explícitamente como suizas.

API administrativa bajo `/api/tournaments/{id}/playoffs`: GET incluye cuadro e historial; POST `/generate`, `/start`, `/advance`, `/matches/{matchId}/result`. Respuestas privadas sin caché. La publicación incluye únicamente el cuadro vigente, semillas, resultados y campeón, sin actor, motivos ni historial administrativo o listas privadas.

No incluye otros tamaños de corte, tercer puesto, dobles eliminatorias, regeneración tras comenzar ni propagación de correcciones a fases ya generadas. No cambia los torneos históricos sin Top.

## Contrato de escritura

Todos los comandos envían `expectedLifecycleVersion`, `expectedMatchesVersion` y `expectedResultsVersion` consultados en la respuesta privada. Regenerar agrega `reason`. Cargar resultado agrega `outcome` (`PlayerOneWin` o `PlayerTwoWin`), `kind` (`Played` o `Forfeit`), `expectedVersion` de la partida y `reason` obligatorio al corregir. El actor se obtiene de la sesión; no se reciben semillas ni puntos del cliente. Conflictos devuelven 409 y requieren recargar; las mutaciones concurrentes no dejan fases ni resultados parciales.

`AddPlayoffs` crea `playoff_brackets`, `playoff_matches` y `playoff_results`, más las referencias de playoffs en los eventos de cierre. La migración no convierte resultados suizos. El downgrade se bloquea cuando existe cualquier cuadro para evitar pérdida de historia.

## Verificación reproducible

Con una base PostgreSQL exclusiva para tests, configurar `ConnectionStrings__TournamentDb` y ejecutar:

```sh
dotnet restore TournamentManager.slnx -p:NuGetAuditMode=all
dotnet tool restore
dotnet tool run dotnet-ef database update --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api
RUN_POSTGRES_INTEGRATION=true dotnet test TournamentManager.slnx
dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/TournamentManager.Infrastructure --startup-project backend/TournamentManager.Api
dotnet list TournamentManager.slnx package --vulnerable --include-transitive
python3 scripts/verify_structure.py
cd frontend
npm test
npm run build
npm audit --audit-level=high
```

En PowerShell, establecer `$env:RUN_POSTGRES_INTEGRATION="true"` antes de ejecutar `dotnet test`. En este equipo se usa WSL para el backend por la limitación nativa de Windows documentada en README.

Las pruebas cubren semillas y desempates, cuadros reemplazados, inicio obsoleto, restricciones de avance/corrección, cierres históricos, privacidad HTTP, CSRF, propietario ajeno con rol y revocación con cookie existente. PostgreSQL verifica ambas órdenes de commit para inicio frente a corrección suiza y avance frente a cambio de ganador. React verifica confirmación, versiones/CSRF, conflictos, ganador bloqueado, pérdida de acceso y presentación pública de campeón/subcampeón.

Verificación ejecutada el 2026-12-03: 131/131 pruebas .NET en WSL con PostgreSQL 16 aislado y `RUN_POSTGRES_INTEGRATION=true`; 66/66 pruebas React; builds backend/frontend correctos; migración aplicada y sin cambios de modelo pendientes; límites de capas correctos. Auditorías NuGet (incluidas transitivas) y npm sin vulnerabilidades reportadas. El test de cierre identifica la final por ID, sin depender del orden aleatorio de los GUID.

Recorrido manual pendiente en navegador: completar suizo con ocho inscriptos; generar, corregir y regenerar Top con motivo; iniciar; completar cuartos, semifinal y final; cerrar y publicar; comprobar tabla suiza separada; reabrir, corregir final y cerrar nuevamente sin republicación automática. Las pruebas HTTP automatizadas cubren el recorrido de generación hasta publicación; no sustituyen la inspección visual manual.
