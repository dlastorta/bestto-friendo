# Reglas de dominio — Tournament Manager

## Récord suizo V-D-E

Cada bye vigente suma una victoria. El forfeit registra una victoria y una derrota. Una partida empatada suma un empate a ambos. Solo cuentan resultados vigentes y byes de rondas no anuladas. Los retiros conservan el récord. Este dato descriptivo no interviene en los puntos, puestos, desempates ni cruces. Los byes no crean rivales.

## Tercer tiempo — Slices 25–27

[Compras, reparto y transferencias](slices/25-27-TERCER-TIEMPO.md). Moneda propia fija desde la primera compra, dos decimales y sobrantes por orden de alta. Reparto general dinámico por asistencia y exclusión, grupos específicos fijos. El pagador conserva su crédito aunque no asista. Transferencias manuales parciales, anulaciones con motivo e historial sin efectos deportivos ni en Finanzas.

## Tercer tiempo — Slice 22 (confirmado el 2026-12-12)

Evento e invitados, módulo independiente por cliente y carga manual del organizador
propietario. Incluye respuestas y asistencia; invitados independientes de jugadores
e inscripciones. Plataforma habilita el módulo, deshabilitar conserva consulta.
Compras y reparto fuera de este slice. Ver [alcance](slices/22-TERCER-TIEMPO.md).

## Clientes y finanzas — confirmado el 2026-12-07

Slice 21 confirmado el 2026-12-11: comprobantes opcionales PDF/JPG/PNG de hasta
5 MB, privados del organizador propietario. Reemplazo con historial; deshabilitar
Finanzas conserva consulta. No cambian importes ni efectos deportivos.
Ver [Slice 21](slices/21-COMPROBANTES.md).

Slice 20 confirmado el 2026-12-11: presupuesto por categoría y estimación manual
de inscripciones pagas; precio sugerido = total × (1 + reserva / 100) / estimación,
redondeado hacia arriba a dos decimales. Sin sugerencia cuando la estimación es cero.
Aplicación explícita solo antes del primer movimiento; guardar presupuestos nunca
cambia automáticamente precios, movimientos ni saldos. Ver [Slice 20](slices/20-PRESUPUESTOS.md).

Datos y cuentas independientes por cliente en una aplicación compartida. Solo la
empresa proveedora habilita módulos. Conservar los datos actuales en un cliente
inicial, sin cambiar IDs ni historial. Deshabilitar finanzas conserva consulta
autorizada y bloquea escrituras.

Pagos y exenciones registrados manualmente, sin pasarela. Moneda por torneo,
dos decimales, pagos parciales y exenciones totales o por importe. Solo el
organizador propietario con rol vigente consulta/escribe. Anulaciones con motivo
e historial; no afectan inscripción, inicio, puntaje ni resultados deportivos.
Moneda y precio quedan fijos desde el primer movimiento, incluso anulado. Los
pagos que excedan la deuda se muestran como crédito, sin devolución automática.

Estado: reglas acordadas y propuestas explícitamente distinguidas. Actualizadas el 2026-11-26.

## 1. Principios acordados

1. Un torneo está asociado a un juego; los juegos tienen afiliaciones o facciones configurables.
2. Los puntos de victoria, empate, derrota y bye son configurables por torneo.
3. Los criterios de desempate son una **lista ordenada** configurable. Ejemplo: Buchholz → OMW% → Buchholz con descarte → criterio adicional. Cada criterio solo rompe empates persistentes del anterior.
4. La configuración de puntuación y desempate se congela cuando el torneo inicia.
5. Un participante no puede recibir más de **un bye** en un torneo.
6. Un bye no equivale a jugar contra un oponente real; las políticas específicas para cada desempate deben definirse y probarse.
7. Un jugador tiene una **biblioteca personal de mazos reutilizables** y presenta uno antes del inicio del torneo; puede inscribirse sin mazo inicialmente.
8. Al presentar el mazo, se guarda un **snapshot histórico e independiente**. El registro del torneo no es un enlace vivo al contenido actual de la biblioteca.
9. El ranking Elo global queda fuera del MVP.

## 2. Identidad y propiedad

- **UserAccount**: identidad autenticada que puede gestionar la biblioteca. No es necesariamente lo mismo que el competidor histórico.
- **Player**: identidad de competidor; puede intervenir en varios torneos.
- **Deck**: recurso de la biblioteca personal, propiedad de un jugador, asociado a un juego, con contenido y metadatos editables.
- **DeckRevision** (conceptual): versión persistente de los cambios significativos de un mazo personal.
- **TournamentParticipant**: participación de un jugador en un torneo.
- **DeckSubmission / TournamentDeckSnapshot**: copia histórica presentada para esa participación.

**Restricción:** la biblioteca personal requiere una política de autenticación/autorización antes de permitir que varios usuarios administren sus propios mazos. Nunca exponer edición de mazos ajenos mediante IDs adivinables.

### Decisiones del Slice 02 (2026-11-24)

- Registro e inicio de sesión por email y contraseña, con sesión mediante cookie.
- Solo un administrador del catálogo (`CatalogAdmin`) puede crear juegos; registrarse no concede ese permiso. Consultar el catálogo sigue siendo público.
- Cada cuenta registrada tiene su propio perfil de jugador. Consultarlo o modificarlo usa la identidad de la sesión, nunca un identificador de dueño provisto por el cliente.
- Política técnica inicial del perfil: nombre visible de 2 a 80 caracteres, sin exigir unicidad; el perfil tiene un identificador distinto de la cuenta.
- Desde el 2026-12-14 el organizador propietario puede inscribir por nombre o apodo a un invitado sin cuenta en un borrador. Cada alta crea un jugador independiente para ese torneo. No se concilian cuentas.
- El organizador propietario puede consultar y corregir el mazo que cargó para un invitado sin cuenta únicamente en borrador. Puede cambiar nombre, lista y facciones. Cada corrección requiere motivo y conserva versión anterior, actor y fecha. La lista queda privada y no puede publicarse. Los jugadores con cuenta siguen administrando sus propios mazos.
- La propiedad de mazos se implementará y verificará en Slice 03. El inicio de sesión con Google queda en el backlog futuro, sin decidir aún cómo vincular cuentas.

### Decisiones del Slice 04 (2026-11-25)

- Solo cuentas con rol `TournamentOrganizer` pueden crear y consultar torneos borrador; son privados del perfil creador. El rol no se concede al registrarse ni por administrar el catálogo.
- El servidor deriva el organizador de la sesión y establece `Draft` al crear. Revocar el rol bloquea acceso con sesiones existentes sin borrar los torneos.
- Cada torneo requiere un juego existente. Nombre de 2 a 120 caracteres, sin unicidad. El Slice 04 no implementa formatos avanzados, edición ni transiciones de estado.
- No se agregan aún puntos, desempates, participantes ni snapshots; estas reglas permanecen en sus slices previstos.

## 3. Juegos, facciones y metadatos

- **Game** contiene las afiliaciones/facciones válidas (ejemplo: clanes en L5R y colores en Magic).
- Cada juego/formato puede definir una cardinalidad de afiliaciones y reglas de combinación. No asumir que todas las facciones son mutuamente excluyentes.
- Los **arquetipos** y **estrategias** deben pertenecer a una taxonomía de juego o formato, no a un enum global rígido.
- Una etiqueta de estrategia puede surgir de la selección del jugador, la revisión del organizador o una clasificación posterior; registrar su origen si se publica como estadística.

### Política técnica provisional del Slice 01 (no decisión permanente de formatos)

Para el catálogo inicial, cada juego declara `minimumFactions` y `maximumFactions` y una lista de facciones únicas. La pertenencia se valida con IDs del propio juego; `min=1` y `max=1` para juegos de una sola afiliación, y valores mayores para combinaciones.

El administrador del catálogo puede agregar y corregir facciones por juego, desactivarlas o reactivarlas y ajustar ambos límites. Se conservan los identificadores y los nombres deben ser únicos incluso entre las inactivas. Los límites se validan sobre las facciones activas (1 a 50). Las nuevas revisiones y presentaciones deben cumplir las reglas vigentes. Las presentaciones previas se conservan sin cambios.

La distinción de principal/secundaria, afiliaciones condicionales y reglas especiales de un juego sigue **pendiente**. No se pretende inferirlas por el simple mínimo/máximo. La edición de un catálogo ya utilizado por torneos también requiere una regla histórica futura.

## 4. Biblioteca personal de mazos

- Un jugador puede tener muchos mazos dentro de un juego.
- Un mazo personal puede editarse, renombrarse o archivarse sin alterar inscripciones históricas.
- Cada edición conserva una nueva revisión lógica; nunca debe reescribir versiones anteriores ni snapshots históricos.
- **Confirmado el 2026-11-25:** lista en texto libre, destinada únicamente a mostrarse. Formato sugerido `N x Nombre de la carta` (N cantidad; x separador), sin parseo ni controles de formato, cartas, cantidades o legalidad. El texto se conserva literalmente; puede estar vacío o no seguir esa sugerencia. Importación y validación por cartas quedan fuera del MVP.
- Slice 03 incluye nombre, juego y facciones como metadatos; etiquetas/arquetipos quedan pendientes. Las facciones respetan pertenencia y cardinalidad del catálogo.
- Solo el propietario autenticado accede a la biblioteca, incluso si otra cuenta es administradora del catálogo. El juego queda fijo al crear; archivar conserva el historial y deja el mazo en modo consulta.

## 5. Presentación del mazo en un torneo

**Regla confirmada:** presentar un mazo de la biblioteca para una inscripción genera una copia histórica de su contenido y metadatos relevantes.

**Privacidad confirmada para Slice 06 (2026-11-25):** solo el jugador puede ver su lista presentada. El organizador únicamente ve si presentó un mazo, sin acceso a su contenido. La autorización se aplica también en API; ocultar el contenido en la interfaz no es suficiente.

**Inscripción confirmada para Slice 06 (2026-11-25):** acceso mediante enlace compartido por el organizador y cuenta autenticada. Se permite inscribirse sin mazo, pero debe presentarse antes del inicio del torneo. El inicio y la comprobación de este requisito se implementan en Slice 07. La primera presentación copia un mazo propio activo del juego compatible; no modifica la privacidad de la biblioteca.

**Reglas propuestas para el MVP:**

- Una inscripción utiliza **un solo mazo**; variantes multideck o cambios entre rondas requieren un slice posterior.
- La copia almacena al menos: identificadores del torneo/participante, mazo original y revisión original (para trazabilidad), nombre, juego/formato, afiliaciones, texto de lista, etiquetas/arquetipo declarados, momento de presentación y hash opcional.
- Modificar un mazo personal **no** cambia la presentación.
- Confirmado en Slice 07: hasta que empiece el torneo, solo el jugador puede reemplazar **explícitamente** su presentación con motivo obligatorio, actor, fecha y versiones anteriores preservadas. El organizador no puede sustituir ni consultar listas ajenas.
- Al iniciar el torneo, se bloquean las presentaciones; excepciones administrativas futuras deberán ser explícitas y auditadas.
- El sistema debe impedir la presentación de un mazo perteneciente a otro juego. Las restricciones de formato más sofisticadas llegarán después.
- Archivar o borrar de la biblioteca no borra automáticamente los datos que respaldan resultados históricos; definir por separado políticas de retención, privacidad y eliminación de datos personales.

### Ejemplo de historia inmutable

1. Un jugador tiene en su biblioteca `León Militar` revisión 3.
2. Se inscribe en `Copa Rokugan` y se almacena `DeckSubmission #1` con el contenido de revisión 3.
3. Actualiza `León Militar` a revisión 4 en su biblioteca. La presentación del torneo continúa siendo la de revisión 3.
4. Si todavía está permitido, selecciona expresamente "actualizar presentación" y se crea una nueva revisión de presentación; nunca se actualiza de forma silenciosa.
5. Iniciado el torneo, la presentación queda bloqueada.

## 6. Resultados, byes y desempates

### Configuración del Slice 05

- El organizador propietario configura las reglas solo en borrador. Los torneos comienzan sin configuración, sin puntajes por defecto.
- Política técnica inicial: puntos entre 0 y 1000000, con hasta dos decimales; victoria, empate, derrota y bye se declaran por separado. No se impone una relación entre esos valores.
- Byes habilitados/deshabilitados con puntaje propio; máximo uno por participante fijo, sin mecanismo de asignación todavía.
- Se conserva una secuencia sin duplicados de Buchholz, OMW% y/o Buchholz con descarte. Puede estar vacía. Esta configuración no implementa fórmulas ni resuelve las variantes pendientes.
- Un guardado desactualizado se rechaza; no se sobrescriben silenciosamente cambios de otra petición.

### Inicio y reglas históricas — Slice 07 (confirmado el 2026-11-26)

- Solo el organizador propietario inicia el torneo. Exige reglas configuradas, al menos dos jugadores inscriptos y presentación de mazo de todos ellos.
- Al iniciar se conserva una copia independiente e inmutable de los puntos por resultado, política de bye y orden de desempates, junto con versión de origen y fecha de inicio. Cambiar reglas posteriormente no debe afectar el torneo ni sus resultados históricos.
- Los cálculos futuros deben usar esa copia histórica. Si cambian las fórmulas o su interpretación, deberán conservar su semántica mediante versionado explícito; las fórmulas siguen pendientes, no se implementan en este slice.
- El estado pasa de `Draft` a `InProgress`. No permite nuevas inscripciones, presentaciones, reemplazos ni cambios de reglas; tampoco un segundo inicio ni volver a borrador. La biblioteca personal puede seguir editándose sin alterar snapshots.
- Inicio y cambios concurrentes se excluyen de forma atómica. Un conflicto exige recargar y revisar antes de reintentar.
- El inicio no publica el torneo ni sus listas. Todo el historial de presentaciones sigue siendo privado del jugador.

### Partidas y resultados — Slice 08

- El organizador propietario crea partidas y carga/corrige resultados en torneos en curso. Los jugadores no reportan resultados en este slice. Estas vistas administrativas siguen privadas.
- Cada partida tiene número de ronda positivo y dos jugadores distintos inscriptos; un jugador participa como máximo en una partida de esa ronda. La numeración es manual, sin apertura/cierre de rondas ni comprobación de que la ronda anterior terminó. La prevención de revancha entre rondas pertenece al algoritmo suizo del Slice 12.
- Resultados iniciales: victoria del primer jugador, victoria del segundo o empate. Tipo `Played` o `Forfeit`; forfeit exige ganador y usa puntos normales de victoria/derrota. No implica retirar al jugador del torneo. No hay bye, doble derrota, marcador de juegos internos ni anulación todavía.
- Primera carga y correcciones guardan actor y fecha. Corregir exige motivo de 1 a 500 caracteres y conserva todas las revisiones. Un conflicto de versión exige recargar; no hay sobrescritura silenciosa.
- Los puntos se derivan de la revisión vigente y de `StartedRules`, sin totales mutables. La futura tabla del Slice 09 reconstruirá acumulados desde esas fuentes y reflejará las correcciones. No se calcula clasificación en Slice 08.
- Las partidas no revelan listas ni referencias de mazos. No se editan contendientes ni se borran partidas/resultados; cualquier futura anulación deberá diseñarse con auditoría.

### Reglas para los resultados futuros

- Los resultados tienen un tipo específico: partida jugada, bye, forfeit/abandono o cualquier otra clase que definamos.
- El bye da los puntos configurados; su efecto en cada fórmula de resistencia debe definirse por algoritmo, sin fabricar por defecto un rival con cero puntos.
- Un jugador no puede recibir un segundo bye, incluso si es el peor clasificado. Si la asignación no es posible con las restricciones, el motor debe reportarlo.
- El orden de los desempates es parte de la configuración congelada del torneo.
- Los puntos y las estadísticas se derivan de resultados verificables; no son contadores que se puedan modificar manualmente sin auditoría.

**Confirmado en Slice 12:** prioridad al peor clasificado elegible y sorteo inicial; ver apartado de suizo. Las fórmulas, forfeits, pendientes y empates finales quedaron definidos en Slice 10.

## 7. Publicación y estadísticas

- Finalizar un torneo no lo publica automáticamente: la publicación es una acción explícita.
- La política de visibilidad debe distinguir al menos: metadatos del mazo, lista de cartas, resultados y campos personales.
- La publicación de una lista no es automática por el hecho de haberla enviado.
- Se pueden calcular popularidades por inscripciones (representación) y rendimientos por partidas efectivamente disputadas; las victorias por bye no cuentan como victorias contra mazos o rivales en los cálculos de enfrentamientos.
- Las estadísticas deben ser históricas y reproducibles desde snapshots, resultados y clasificaciones registradas; no depender del contenido vivo de la biblioteca personal.
- No mezclar estadísticas de distintos juegos o formatos por accidente.

## 8. Invariantes a probar

- Un jugador no puede enviar un mazo de otro juego al torneo.
- Un usuario no puede editar mazos de otro propietario.
- Editar o archivar un mazo de la biblioteca no altera presentaciones históricas.
- Una inscripción no puede comenzar el torneo sin cumplir la política de mazo requerida por ese torneo.
- Las reglas de puntuación y desempate permanecen bloqueadas tras el inicio.
- Un participante nunca recibe dos byes.
- La tabla aplica los desempates en la secuencia configurada.
- Las estadísticas de win rate por mazo no tratan los byes como enfrentamientos.
- El torneo puede finalizarse sin hacerse público, y una lista privada no debe mostrarse por error en la página publicada.

## Tabla básica — Slice 09 (confirmado)

- Visible al organizador propietario con rol vigente y a jugadores inscriptos, nunca pública. Si el organizador pierde su rol pero está inscripto, conserva únicamente el acceso de participante a la tabla.
- Puntos de mayor a menor desde resultados vigentes y reglas históricas; pendientes no suman. Todos los inscriptos aparecen, incluso con cero puntos.
- Igual puntaje implica igual puesto, con numeración 1, 1, 3. Orden secundario por ID solo estabiliza la presentación, no rompe empates deportivos.
- Las correcciones se reflejan al consultar nuevamente, sin sumar revisiones anteriores. No aplica desempates, byes ni estadísticas de win rate.

## Desempates — Slice 10 (confirmado)

Buchholz suma puntos actuales de rivales de partidas jugadas; Buchholz con descarte quita una contribución mínima. OMW% promedia la proporción de victorias de cada rival (empate=0,5), con mínimo exacto 1/3 por rival, sin depender de puntos configurables. Forfeits y pendientes no cuentan como enfrentamientos ni en MWP, aunque los puntos de forfeit siguen en los totales de rivales usados por Buchholz. Repeticiones de rival cuentan por encuentro. Sin rivales computables, valor cero. Si persiste igualdad tras toda la cadena, compartir puesto.

Torneos ya iniciados conservan versión 0 (solo puntos); nuevos inicios capturan versión 1. Toda evolución debe preservar semántica histórica. Comparaciones exactas sin desempatar por redondeo. Ver casos, contrato y transición en [Slice 10](slices/10-DESEMPATES.md). El tratamiento confirmado de byes se detalla a continuación.

## Byes — Slice 11 (confirmado)

Asignación manual del organizador propietario en torneo en curso con byes habilitados; solo inscriptos sin partida en esa ronda ni bye previo. Máximo uno por ronda y por jugador en el torneo, exclusivamente con cantidad impar de inscriptos. Otorga puntos congelados sin rival ficticio ni contribución a MWP o lista de rivales de Buchholz/OMW%; sus puntos sí integran el total del jugador usado por sus rivales en Buchholz. Actor y fecha inmutables, sin edición/cancelación. Nuevos inicios congelan ByePolicyVersion=1; torneos ya iniciados conservan versión 0 sin asignación. Elección automática definida en Slice 12. Ver [contratos](slices/11-BYES.md).

## Suizo — Slice 12 (confirmado)

Primera ronda al azar, incluido el bye si hay cantidad impar; conservar orden sorteado. Desde la segunda, ordenar por puntos y cadena de resistencia histórica y armar desde abajo hacia arriba, prefiriendo rivales cercanos sin repetir ningún enfrentamiento, incluidos forfeits. Bye al peor clasificado sin bye previo que permita completar los cruces; probar siguientes elegibles si hace falta. Explorar alternativas en lugar de aceptar revanchas. Si no hay solución, error sin guardado parcial.

No comenzar una ronda sin completar asignaciones y resultados de todas las anteriores. Generar la siguiente ronda completa sin sobrescribir rondas manuales. Los nuevos torneos también respetan avance y no revancha en creación manual; los históricos conservan modalidad anterior. Correcciones no regeneran cruces existentes. PairingAlgorithmVersion=1 para nuevos inicios, 0 para históricos. Ver [detalles y límites técnicos](slices/12-SUIZO.md).

## Playoffs futuros — Correcciones antes del Top (confirmado)

Antes de comenzar un Top 8, el organizador podrá corregir resultados de las rondas previas y regenerar explícitamente el cuadro usando la clasificación actualizada. Conservar el cuadro reemplazado en el historial; no reescribirlo silenciosamente. Es la extensión del criterio de regeneración de la última ronda al cuadro de playoffs aún no iniciado.

Playoffs quedan fuera del MVP original. El tratamiento de correcciones cuando el Top ya comenzó fue confirmado posteriormente en Slice 16, al final de este documento; no autoriza anular partidas de playoffs ya disputadas.

## Cierre y regeneración — Slice 13 (confirmado)

El organizador propietario finaliza tras al menos una ronda y con todas las rondas existentes completas: todos los inscriptos asignados y todos los resultados cargados. El cierre no publica ni cambia la privacidad. Los torneos manuales históricos conservan su numeración, aunque tenga saltos.

Después del cierre, reabrir explícitamente con motivo permite corregir resultados y finalizar otra vez, sin generar/regenerar rondas, partidas ni byes. Cada cierre conserva las versiones exactas de resultados y asignaciones que lo sustentaron; las correcciones no borran cierres previos.

Antes del primer cierre, el organizador puede corregir resultados y pedir explícitamente regenerar solo la última ronda. Recalcular desde las rondas anteriores con reglas congeladas, reemplazar pares y bye y dejar nuevos resultados pendientes. Los resultados/asignaciones reemplazados quedan anulados para los cálculos, conservados en historial. No se regeneran rondas automáticamente. Esta decisión amplía la restricción anterior del Slice 12 sin permitir borrar historial ni editar contendientes directamente.

## Publicación — Slice 14 (confirmado)

Solo el organizador propietario con rol vigente publica/retira un torneo finalizado. La página se consulta sin sesión mediante enlace y muestra nombre del torneo, juego, fechas, nombres visibles de jugadores, clasificación, enfrentamientos, resultados y byes. No expone email, cuenta, tokens de inscripción, fuentes de biblioteca ni motivos administrativos.

La presentación (nombre y lista literal) permanece privada salvo autorización explícita de su jugador. El permiso pertenece a ese snapshot, puede revocarse y no da acceso a la biblioteca o al historial de presentaciones. Reemplazar la presentación exige autorizar nuevamente. El organizador no puede decidir por el jugador. Esta autorización constituye la ampliación explícita de la privacidad del Slice 06.

Reabrir un torneo publicado retira su publicación atómicamente; volver a cerrar exige publicar otra vez. Retirar la publicación o el consentimiento impide nuevas lecturas públicas, sin prometer borrar copias previamente guardadas por terceros. Ver [Slice 14](slices/14-PUBLICACION.md).

## Taxonomía y metajuego — Slice 15 (confirmado)

CatalogAdmin gestiona formatos y arquetipos por juego. El jugador elige un arquetipo opcional para su mazo; revisiones y presentaciones conservan clasificación y nombres históricos, con origen declarado por el jugador. Sin clasificación automática ni edición del organizador sobre mazos ajenos.

Las estadísticas públicas incluyen solo torneos publicados y presentaciones con consentimiento vigente. Mostrar cobertura y exclusiones; retirar publicación o consentimiento excluye nuevas consultas. La clasificación de presentaciones privadas no se revela ni se utiliza para categorizarlas públicamente.

El usuario eligió resultados y puntos por torneo, no un porcentaje de rendimiento: victorias, empates, derrotas y puntos según StartedRules. Excluir byes, forfeits, pendientes y rondas anuladas de estos enfrentamientos, sin modificar los puntos de la tabla deportiva. Separar formatos y torneos; popularidad sobre inscripciones autorizadas de cada grupo. Sin arquetipo: Sin clasificar; sin partidas: Sin datos. Ver [contratos y casos](slices/15-METAJUEGO.md).

## Playoffs — Slice 16 (confirmado el 2026-12-03)

Top 8 opcional tras suizo completo, mínimo ocho jugadores, eliminación directa sin tercer puesto. Cruces 1–8, 4–5, 2–7, 3–6 y cuadro fijo. Igualdades residuales: sorteo auditado para semillas. Antes del inicio explícito se puede regenerar con historial; después, corregir el suizo no cambia el cuadro. Sin empates; cambiar ganador solo antes de generar la siguiente fase. Amplía el apartado de playoffs futuros; ver [política](slices/16-PLAYOFFS.md).

## Identidad — Slice 17 (2026-12-04)

Email verificado obligatorio, incluidas cuentas existentes. Recuperación por enlace de correo. Google no fusiona cuentas por email: vinculación explícita desde la cuenta autenticada. No concede roles. Ver [política](slices/17-SEGURIDAD-CUENTAS.md).

## Slice 23 — Plan del suizo

El organizador estima al menos dos jugadores. Se sugieren tres rondas hasta ocho,
cuatro hasta dieciséis, cinco hasta treinta y dos y una más por cada duplicación.
Se recomienda Top 8 desde diecisiete. El organizador puede ajustar el plan hasta
iniciar. Para iniciar con Top se necesitan al menos ocho inscriptos reales.

El plan limita rondas manuales y generadas. Tras el primer registro del último
resultado de una ronda completa se intenta generar la siguiente hasta el límite.
El bye cuenta como asignación. Si no hay cruces válidos se conserva el resultado.
Una corrección nunca genera rondas. El cuadro requiere haber completado el plan
y confirmación expresa. El cierre sigue siendo explícito. Sin plan se mantienen
las reglas históricas y el avance por solicitud del organizador.

## Slice 24 — Retiro en el suizo

Solo el organizador propietario puede registrar un retiro durante la ronda suiza
vigente. El jugador cuenta para esa ronda, incluso si se regenera. Su partida
requiere resultado o forfeit y conserva el bye que le haya correspondido.
Se puede marcar el retiro al confirmar el primer resultado de su partida.

Desde la ronda siguiente se excluye al retirado de los cruces y del cálculo de
paridad para el bye. Se conservan posición, puntos, rivales y desempates.
Solo los activos pueden clasificar al Top 8. Con menos de ocho activos no se
genera el cuadro. Con menos de dos se detiene el avance y el organizador puede
cerrar al completar la ronda. El retiro no cambia los movimientos ni saldos.

Se puede deshacer con motivo antes de crear la ronda siguiente, generar el Top
o finalizar. Reabrir para corregir resultados no permite modificar retiros.
