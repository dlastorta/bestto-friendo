# Roadmap — Tournament Manager

## [Slices 25–27 — Tercer tiempo](slices/25-27-TERCER-TIEMPO.md)

- 25. Registrar compras con concepto, importe, pagador e historial de anulaciones.
- 26. Distribuir el total sin perder centavos y sugerir transferencias que salden las cuentas.
- 27. Permitir exclusiones generales, grupos por compra y registro manual de liquidaciones.

Solo el organizador propietario puede operar. Conservar el aislamiento por cliente,
la consulta con el módulo deshabilitado y la independencia de Finanzas.

## [Slice 24 — Retiros por ronda](slices/24-RETIROS.md)

Registrar en qué ronda se retiró un jugador y mostrarlo en la clasificación.
Preservar las partidas, los resultados, los puntos y los byes ya registrados.
El retiro es independiente del forfeit. Validar las asignaciones según los
participantes de cada ronda y conservar la auditoría del organizador.

## [Slice 23 — Formato, inicio y carga de resultados](slices/23-PERMISOS-Y-VALIDACIONES.md)

Sugerir rondas y Top 8, permitir cambios en borrador, explicar impedimentos de inicio
y avanzar al completar una ronda planificada. Separar correcciones e historial.
Continuar la revisión de avisos por campo en los demás módulos.

## Edición de facciones y mazos de invitados

Editar facciones y límites por juego con rol de catálogo. Permitir al organizador propietario corregir el mazo manual en borrador con motivo e historial. Verificar versiones, aislamiento y bloqueo al iniciar.

## Inscripción manual — 2026-12-14

El organizador propietario anota invitados sin cuenta en borradores y carga su mazo antes del inicio. Verificar permisos, CSRF, concurrencia, privacidad y participación deportiva. Sin conciliación de cuentas.

## Navegación y usabilidad — 2026-12-13

1. Separar inicio, cuenta, biblioteca, inscripciones, torneos, catálogo, estadísticas y administración por permisos.
2. Dar al torneo una vista propia con secciones según estado. Mantener el historial de módulos en solo lectura.
3. Verificar navegación móvil, atrás, recarga, enlaces públicos, invitaciones, recuperación y pérdida de acceso.

La aceptación requiere poder acceder a cada función desde el menú o el torneo sin recorrer módulos ajenos. Sin cambios de reglas deportivas.

## Próximas entregas autorizadas — 2026-12-07

Slice 22 autorizado el 2026-12-12: [Tercer tiempo: evento e invitados](slices/22-TERCER-TIEMPO.md).
Módulo independiente, administración manual del organizador propietario; evento,
invitados, respuestas y asistencia, con historial y solo lectura al deshabilitarlo.
Aceptación: API/React, migración por cliente, habilitación exclusiva de plataforma,
aislamiento, CSRF y conflictos concurrentes sin pérdida de historial. Compras y
reparto quedan para un slice posterior. Implementado y verificado localmente:
226 tests backend, 95 frontend, builds/migración/auditorías y flujo visual correctos.
Pendiente de revisión e integración.

Slices 18–21 integrados en `main` el 2026-12-12 mediante PR #21 y #22.
Los estados de revisión anteriores se conservan abajo como registro de entrega.

Slice 21 autorizado el 2026-12-11: [comprobantes de gastos](slices/21-COMPROBANTES.md).
Archivos privados, historial de reemplazos y consulta al deshabilitar Finanzas.
Aceptación: API/React, migración por cliente, permisos/CSRF, límites de archivos,
descarga de revisiones y concurrencia sin archivos huérfanos ni cambios de saldos.
Implementado y verificado localmente: 216 tests backend y 89 frontend. Pendiente
de revisión; limitación de comprobación visual de descarga documentada en el slice.

Slice 20 autorizado el 2026-12-11: [presupuestos y precio sugerido](slices/20-PRESUPUESTOS.md).
Sobre Finanzas, con aplicación explícita del precio antes del primer movimiento.
Implementado y verificado localmente (199 tests backend y 86 frontend); pendiente
de revisión/integración sobre los slices 18–19.

1. [Slice 18: clientes y módulos](slices/18-CLIENTES-MODULOS.md): aislamiento completo,
   panel exclusivo de plataforma y consulta histórica al deshabilitar gastos.
2. [Slice 19: finanzas manuales](slices/19-FINANZAS.md): pagos, exenciones, gastos y
   saldos por torneo, sin plataforma de pagos. Implementar sobre el aislamiento del 18.

Estado: Slices 01–17 implementados; Google real pendiente de credenciales. Slices
18–19 implementados y verificados localmente, pendientes de revisión e integración.
Actualizado el 2026-12-10. Resultados en [Slice 19](slices/19-FINANZAS.md).

## Objetivo

Aplicación web para organizar torneos de distintos juegos, comenzando por el sistema suizo; registrar resultados y mazos utilizados; publicar torneos finalizados; y analizar metajuegos. Backend en ASP.NET Core, frontend React + TypeScript, PostgreSQL con EF Core. Monorepo y arquitectura modular monolítica por vertical slices.

## Principios de planificación

- Cada slice entrega una capacidad de usuario verificable de punta a punta (UI/API/persistencia/tests cuando aplique).
- Solo se construyen capacidades que el slice actual necesita; no implementar anticipadamente el ranking Elo, importadores, validación de cartas ni otros formatos de torneo.
- Los cortes entre slices son orientativos: pueden dividirse si resultan grandes, sin perder la capacidad funcional como unidad de entrega.
- Mantener un conjunto pequeño de pruebas de reglas de negocio y pruebas de integración por slice.
- No confundir un mazo reutilizable de la biblioteca con la inscripción histórica de ese mazo en un torneo.
- La implementación por vertical slices **no** permite acoplamiento entre capas: `Domain` y `Application` jamás deben usar EF Core, DbContext o Npgsql; adaptadores de persistencia exclusivamente en `Infrastructure`.

## Roadmap — MVP

| Slice | Entrega observable | Criterios mínimos de aceptación |
|---|---|---|
| 00. Bootstrap | Monorepo, API, React, PostgreSQL, migraciones y health check. | La solución corre localmente; pipeline de tests básico. |
| 01. Catálogo de juegos | Crear/listar juegos y definir sus afiliaciones/facciones y reglas de selección (una o varias). | No se puede asignar una facción de otro juego. |
| 02. Identidad mínima de jugador | Cuenta por email/contraseña, sesión por cookie y perfil propio. | Registro/login/logout, aislamiento de perfiles y creación de juegos solo para administradores del catálogo. La propiedad de mazos se verificará en Slice 03; invitados y conciliación siguen pendientes. |
| 03. Biblioteca personal de mazos | Crear, listar, consultar, editar y archivar mazos por juego. | Un jugador mantiene varios mazos; editar uno genera una nueva revisión lógica y no altera versiones utilizadas en torneos. |
| 04. Crear torneos | Crear/listar/consultar torneos borrador asociados a juego. | Juego válido; rol `TournamentOrganizer` obligatorio y borradores privados del creador. Formatos avanzados postergados. |
| 05. Reglas de torneo | Configurar puntos por resultado, política de bye y secuencia ordenada de criterios de desempate. | Orden de desempate persistido; configuración editable solo en borrador. |
| 06. Inscripciones y deck snapshot | Inscribir jugadores y seleccionar un mazo propio del juego compatible; almacenar copia del mazo presentado. | La inscripción referencia al mazo de origen **y** conserva un snapshot autónomo; modificaciones posteriores en biblioteca no lo actualizan. |
| 07. Comenzar torneo | Validar arranque y conservar reglas históricas independientes; bloquear inscripciones y presentaciones. | Organizador propietario, reglas configuradas, mínimo dos jugadores y todos los mazos presentados. Solo el jugador puede sustituir su presentación antes del inicio, con motivo e historial privado. |
| 08. Partidas manuales y resultados | Crear enfrentamientos manuales, cargar/corregir resultados y registrar el motivo (jugado, forfeit, etc.). | Puntos de cada partida derivados de reglas históricas y recalculados al corregir, con historial. La clasificación agregada del Slice 09 debe reconstruirse desde resultados vigentes. |
| 09. Tabla básica | Mostrar clasificación por puntos. | Se reconstruye desde resultados y reglas; no usa un total mutable como fuente de verdad. |
| 10. Cadena de desempates | Configurar y calcular secuencialmente Buchholz, OMW%, Buchholz con descarte, según definiciones concretas. | Si persiste igualdad se evalúa el criterio siguiente, sin reordenar arbitrariamente. Implementar políticas de rondas no jugadas antes de aceptar resultados oficiales. |
| 11. Byes | Soportar asignación y resultados de bye según política. | Máximo un bye por jugador en el torneo; bye distinguible de partidas jugadas y forfeit. |
| 12. Emparejamientos suizos | Generar rondas y prevenir rivales repetidos, respetando restricciones de bye y reglas definidas. | Emparejamientos válidos o error explicativo cuando las restricciones impiden generarlos. |
| 13. Finalizar torneo | Cierre, clasificación final y conservación histórica. | Solo se finaliza bajo condiciones validadas; queda historial de correcciones. |
| 14. Publicación | Página pública de resultados y metadatos permitidos. | Finalizar y publicar son acciones separadas; configuración de visibilidad de las listas. |
| 15. Taxonomía y metajuego básico | Arquetipos/estrategias por juego o formato, clasificación manual y primeros gráficos. | Filtrar por juego, formato y torneo; popularidad por inscripciones autorizadas; victorias/empates/derrotas y puntos históricos por torneo en partidas efectivamente jugadas (decisión confirmada de Slice 15, sin win rate). |

### Entregas intermedias sugeridas

- **M1 (00–03):** usuario con biblioteca personal reutilizable.
- **M2 (04–07):** torneo configurado con jugadores inscriptos y mazos históricamente preservados.
- **M3 (08–12):** torneo suizo operable y tabla con desempates.
- **M4 (13–15):** resultados publicados y estadísticas de mazos.

## Fuera del MVP

- Ranking Elo global.
- Biblioteca avanzada de cartas, validación de legalidad e importadores específicos de juegos.
- Torneos por equipos, eliminatorias y múltiples fases.
- Múltiples mazos por jugador en un mismo torneo o cambio entre rondas (si un reglamento lo requiere, será feature separado).
- Cálculo automático de estrategia/arquetipo a partir de cartas.
- Integración automática con páginas de terceros para publicación.

## Mejora futura — Inicio de sesión con Google

Solicitada el 2026-11-24. Incorporar Google como proveedor de inicio de sesión conservando el perfil y la propiedad de la biblioteca. No incluido en Slice 02. Antes de implementarlo, definir vinculación/desvinculación de cuentas, verificación de email y recuperación; no fusionar cuentas automáticamente solo por coincidencia de email.

## Herramienta posterior al MVP — Swagger UI

Acordado el 2026-11-25 y retomado tras integrar Slice 15: Swagger UI en `/swagger`, solo en Development, reutilizando `/openapi/v1.json`. Sesión por cookie y CSRF existentes, sin cambios de permisos ni dominio. No es un nuevo slice funcional numerado. Ver [uso y verificaciones](SWAGGER.md).

## Backlog futuro — Finanzas y tercer tiempo (fuera del MVP)

Las entregas de Finanzas y Tercer tiempo se detallan en los slices 19–22 y 25–27.

- **Gestión económica de torneos:** presupuesto por categoría, estimación de inscripciones pagas, precio sugerido con reserva configurable y ajuste manual, pagos y exenciones, gastos reales con pagador y comprobantes opcionales, ingresos/egresos/resultado, moneda y redondeo por evento.
- **Tercer tiempo:** evento opcional asociado al torneo, invitados incluso no competidores, respuestas Sí/No/NS/NC, confirmación de asistencia, compras y reparto equitativo, saldos, transferencias sugeridas y liquidaciones. Inscripción y asistencia independientes del torneo.
- **Tercer tiempo — Reparto avanzado:** extensión del reparto básico para definir participantes específicos por gasto, excluir personas del reparto general o particular y calcular saldos individuales respetando las compras realizadas, incluso por quienes no asisten o no participan del reparto.

Los módulos financieros son independientes de clasificación, emparejamiento y puntuación. Deben preservar auditoría, privacidad, exactitud monetaria y evitar doble contabilización. Ver [reglas y propuestas financieras](TOURNAMENT_RULES.md).

## Definition of Done por slice

1. Caso de uso y criterios de aceptación documentados.
2. Contrato de API y permisos definidos.
3. Validaciones y reglas de dominio probadas.
4. Persistencia y migraciones controladas cuando corresponda.
5. UI utilizable si el caso de uso es visible al organizador/jugador.
6. Tests automáticos ejecutándose y demostración manual reproducible.
   - Los límites de dependencia entre Domain, Application, Infrastructure y API pasan los checks de arquitectura.
7. Documentación de reglas y decisiones actualizada.

## Lista de cartas confirmada

- Formato de listas confirmado: texto libre para mostrar, con `N x Nombre de la carta` como sugerencia, sin validación de cartas ni cantidades.

## Decisiones aún pendientes

- Facciones principales/secundarias, combinación de colores y sus restricciones por juego/formato.
- Ampliaciones de la política de visibilidad fuera de lo confirmado en Slices 14 y 15.
- Variantes futuras de suizo fuera de la política confirmada en Slice 12.
- Conciliación futura de invitados con una cuenta.

## Implementación actual

- **Slice 01:** catálogo y reglas conservados. Ver [`slices/01-CATALOGO.md`](slices/01-CATALOGO.md).
- **Slice 02:** identidad mínima, perfil propio y autorización del catálogo. Ver [`slices/02-IDENTIDAD.md`](slices/02-IDENTIDAD.md). No incluye mazos ni invitados.
- **Slice 03:** biblioteca privada por juego, edición con revisiones y archivo. Lista de cartas literal, sin controles. Ver [`slices/03-BIBLIOTECA.md`](slices/03-BIBLIOTECA.md). No incluye snapshots de torneo.
- **Slice 04:** borradores privados para organizadores, con creación/listado/consulta por juego. Ver [`slices/04-TORNEOS.md`](slices/04-TORNEOS.md).
- **Slice 05:** configuración explícita de puntos, byes y orden de desempates solo en borrador; todavía sin cálculos. Ver [`slices/05-REGLAS.md`](slices/05-REGLAS.md).
- **Slice 06:** inscripción por enlace sin mazo inicial, presentación posterior de snapshot privado y estado visible al organizador. Ver [`slices/06-INSCRIPCIONES.md`](slices/06-INSCRIPCIONES.md).
- **Slice 07:** inicio, reglas históricas autónomas y sustitución auditada privada antes del inicio. Ver [`slices/07-INICIO.md`](slices/07-INICIO.md).
- **Slice 08:** partidas manuales por ronda, resultados y correcciones auditadas con puntos históricos. Ver [`slices/08-PARTIDAS.md`](slices/08-PARTIDAS.md).

- **Slice 09:** tabla por puntos para organizador e inscriptos, puestos compartidos y reconstrucción desde resultados vigentes. Ver [contratos](slices/09-TABLA.md).

- **Slice 10:** cadena exacta versionada; fórmulas y exclusión de forfeits confirmadas. Ver [contratos](slices/10-DESEMPATES.md). Política manual de byes confirmada en Slice 11.

- **Slice 11:** byes manuales, límites por ronda/jugador, imparidad, puntos históricos y exclusión de enfrentamientos. Ver [contratos](slices/11-BYES.md).

- **Slice 12:** sorteo inicial, siguientes rondas desde abajo de la tabla, sin revanchas, bye elegible, avance con resultados completos y guardado atómico. Ver [contratos](slices/12-SUIZO.md).

## Playoffs futuros — Regeneración del cuadro

Antes de iniciar un Top 8, permitir correcciones de resultados previos y regeneración explícita del cuadro desde la clasificación actualizada, preservando el cuadro reemplazado en el historial. Confirmado por el usuario; fuera de Slice 13 y del MVP original. La política posterior al inicio quedó confirmada en Slice 16, abajo.

## Slice 13 — Alcance confirmado

Cierre manual con todas las rondas completas, reapertura con motivo solo para corregir resultados y volver a cerrar. Antes del primer cierre se permite regenerar explícitamente únicamente la última ronda, preservando versiones y resultados anulados. Nunca regenerar después del cierre, tampoco al reabrir. Finalizar no publica. Ver [contratos y verificación](slices/13-CIERRE.md).

## Slice 14 — Alcance confirmado

Publicación y retiro por organizador propietario de torneos finalizados, lectura anónima por enlace. Presentaciones privadas salvo autorización individual y revocable del jugador. Reabrir retira publicación; cerrar nuevamente no republica automáticamente. Ver [detalle](slices/14-PUBLICACION.md).

## Slice 15 — Alcance confirmado

CatalogAdmin crea formatos/arquetipos; cada jugador clasifica su mazo opcionalmente y la presentación conserva una copia histórica. Estadísticas públicas solo de torneos publicados y presentaciones autorizadas, con cobertura y revocación. Rendimiento con resultados y puntos históricos por torneo, sin porcentaje agregado. Ver [contratos y verificación](slices/15-METAJUEGO.md).

## Slice 16 — Playoffs / Top 8 (en implementación)

Entrega autorizada después del MVP: Top 8 opcional, cuadro fijo, sorteo auditado, regeneración previa al inicio, avance, cierre y publicación. Ver [alcance y aceptación](slices/16-PLAYOFFS.md). Swagger permanece en su PR independiente.

## Slice 17 — Seguridad de cuentas (en implementación)

Verificación obligatoria de email, recuperación de contraseña e inicio/vinculación segura con Google. SMTP configurable y buzón local. Ver [alcance](slices/17-SEGURIDAD-CUENTAS.md).

Ampliación autorizada el 2026-12-05: límites globales, por cuenta/IP, operaciones
costosas, concurrencia y tamaño de cuerpos; proxy explícito y mensajes 429 sin
reintentos. Aceptación: presupuestos independientes entre jugadores autenticados
de una red, rechazo previo al trabajo protegido, configuración validada, pruebas
aisladas y conservación de permisos/CSRF. Ver [operación](ABUSE_PROTECTION.md).
