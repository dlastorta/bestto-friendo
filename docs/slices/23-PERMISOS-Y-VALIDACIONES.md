# Slice 23 — Permisos, validaciones y mensajes de error

El primer bloque cubre inicio, formato, rondas, Top 8 y mensajes compartidos.
Se conservan los permisos y la privacidad. Queda revisar cada formulario de los demás módulos en móvil y escritorio.

## Criterios de aceptación

- Si el usuario carece de permiso, ocultar la acción en menús, pantallas y formularios.
  En módulos de solo lectura conservar las consultas autorizadas y ocultar las escrituras.
  La API debe seguir comprobando permisos, propiedad y cliente en cada petición,
  incluso por enlace directo o después de revocar un rol.
- Si tiene permiso pero falta un requisito, mostrar la acción deshabilitada con
  el motivo visible y un paso concreto para resolverlo. Usar las validaciones del
  servidor y volver a comprobarlas al ejecutar la operación.
- Mostrar los errores de campo junto al dato que debe corregirse. Cuando falle
  una operación, llevar el foco al aviso junto a la acción, anunciarlo a lectores
  de pantalla y conservar los datos válidos mientras el usuario mantenga acceso.
- Distinguir sesión vencida, pérdida de permisos, datos desactualizados, validación,
  problemas de conexión y fallos internos. Explicar qué pasó y qué hacer a continuación.
  Evitar códigos HTTP aislados. Ante fallos internos dar una referencia de diagnóstico
  sin exponer SQL, credenciales, trazas ni datos privados.

## Caso de aceptación para el inicio de un torneo

Con siete de ocho mazos presentados, el organizador ve «Iniciar torneo»
deshabilitado y un aviso como «Falta 1 mazo de 8. Yajinden todavía no presentó
su mazo», con enlace a Inscripciones. Ofrecer «Cargar mazo» solo si es un invitado
que ese organizador puede gestionar. Actualizar el estado al completar la presentación.
Quien carece de permiso para iniciar el torneo no ve la acción.

## Simplificación de la interfaz

Revisar la cantidad de botones visibles en cada pantalla. Priorizar la acción
habitual según el estado y agrupar las opciones secundarias. En Rondas, destacar
la generación automática cuando esté disponible y dejar la creación manual y el
reemplazo de la última ronda como opciones secundarias. Conservar las confirmaciones
y el acceso a los torneos históricos de modalidad manual.

- Al generar o reemplazar una ronda con éxito, mostrar automáticamente la última
  ronda vigente, con su número, cruces y bye si corresponde. Llevar el foco al
  encabezado de esa ronda sin exigir otra consulta ni desplazamiento manual.
- Mostrar «Cargar resultados» como acción principal junto a los cruces de la
  ronda vigente cuando haya partidas pendientes y el usuario tenga permiso.
  Debe abrir directamente la carga de resultados de esa ronda, sin tener que
  buscar el botón en otra sección. Verificar su visibilidad en móvil y escritorio.
- Al entrar en «Cargar resultados», mostrar únicamente las partidas de la ronda
  actual, tanto las pendientes como las que ya tienen resultado. No desplegar
  formularios de rondas anteriores.
- Para corregir un resultado anterior, elegir la ronda en el selector de rondas, ver sus
  partidas y abrir «Corregir resultado» solo en la partida elegida. Conservar
  el motivo y la auditoría. Al guardar, permanecer en esa ronda. No modificar
  otras partidas, cruces, byes ni el estado del torneo. La tabla se recalcula
  a partir del resultado corregido sin regenerar rondas ni el cuadro de playoffs.
  Respetar los permisos y las reglas de cierre. Las versiones anuladas siguen
  disponibles solo para consulta.

## Carga compacta e historial separado en suizo y Top 8

- Retirar de la carga de partidas los historiales de modificaciones, incluso
  los desplegables cerrados. Reunirlos en una opción independiente «Historial»
  del torneo, accesible según permisos. Conservar las versiones, el resultado
  anterior y el nuevo, el motivo, el autor y la fecha de cada corrección.
- En el Top 8 mostrar la fase, el número de partida y los dos jugadores en una
  fila compacta. Para partidas pendientes, usar la misma selección directa de
  ganador y confirmación que en el suizo. Por ejemplo, «¿Confirmás que Ariel
  le ganó a Yajinden en cuartos de final?». Permitir forfeit, sin empates.
- Para partidas resueltas mostrar el resultado y, cuando corresponda, la acción
  «Corregir resultado». Solo al elegirla abrir los controles de esa partida y
  pedir el motivo obligatorio. Al cancelar o guardar volver a la vista compacta.
  En el Top 8 mantener el bloqueo de cambio de ganador si ya se generó la fase siguiente.

## Carga rápida de resultados y avance automático del suizo

- En cada partida pendiente, reemplazar el desplegable por una casilla junto
  al nombre de cada jugador. Solo se puede elegir un ganador. Mantener opciones
  explícitas para empate y victoria por forfeit según las reglas vigentes.
- Al marcar un ganador, abrir un diálogo como «¿Confirmás que Alex le ganó a
  Ariel en la ronda 2?». «Confirmar» guarda el resultado una sola vez. «Cancelar»
  o cerrar el diálogo restaura la selección anterior sin guardar ni avanzar.
- Al guardar el último resultado pendiente de la ronda actual, generar y mostrar
  automáticamente la siguiente ronda suiza si corresponde. Verificar en el servidor
  que todos estén asignados, incluido el bye cuando corresponda. Evitar duplicados
  ante reintentos o confirmaciones simultáneas. Una corrección histórica nunca
  dispara este avance.
- Si el resultado se guardó pero no se pueden generar los cruces, conservarlo,
  explicar el impedimento y permitir reintentar solo la generación.

## Configuración del torneo y fin del suizo

- Al crear el torneo, calcular y sugerir la cantidad de rondas suizas y si
  conviene incluir un Top 8. Mostrar el criterio usado. El organizador puede
  modificar ambas sugerencias y guardar su propia configuración.
- Usar la cantidad de rondas elegida por el organizador como límite del avance
  automático. Al completar la última ronda, ofrecer «Generar Top 8» si está
  habilitado o «Finalizar torneo» si no lo está. Ambas acciones requieren
  confirmación. No generar una ronda suiza adicional.
- Respetar el mínimo de ocho inscriptos para el Top 8. Si no se alcanza,
  explicar el impedimento antes de intentar generar el cuadro.

**Confirmado.** Usar la estimación del organizador. Sugerir 3 rondas hasta 8,
4 hasta 16, 5 hasta 32 y una más por cada duplicación. Sugerir Top 8 desde 17.
Permitir editar hasta iniciar. Si elige Top 8 y hay menos de ocho inscriptos,
indicar que puede cambiar el formato o completar las inscripciones antes del inicio.
Los torneos sin plan conservan el avance manual.

## Retiro de un jugador por ronda (drop)

Fuera de este bloque por decisión del organizador. Permitir marcar que un jugador se retiró del torneo
en una ronda concreta y consultar desde cuándo dejó de participar. Distinguir
el retiro del torneo del forfeit de una partida.

**Propuesta pendiente de confirmación.** El organizador registra el retiro en
la ronda actual. Si queda una partida pendiente, registra su resultado o forfeit
por separado. Permitir confirmar el retiro junto con el último resultado para
que el avance automático no empareje al retirado en la ronda siguiente.
Conservar lo ya jugado y mostrar «Retirado en ronda N» en la tabla. Considerar
solo jugadores activos al generar nuevos cruces, calcular la paridad para el bye
y seleccionar clasificados al Top 8.

Definir antes de implementar la reversión de errores, el retiro con un cuadro
ya generado, el cierre si quedan menos de dos activos y el efecto en Finanzas.

## Verificación

Cubrir con pruebas de API y frontend los permisos por rol y propietario, el modo
de solo lectura, la revocación durante la sesión y los requisitos pendientes.
Probar en escritorio y móvil que el aviso se vea sin buscarlo fuera del formulario
y que se pueda completar la corrección usando el teclado.

### Recorrido manual pendiente

1. Probar con ancho de 360 px y de escritorio. Estimar 17 y ajustar a tres rondas sin Top.
2. Con ocho invitados y siete mazos, comprobar el aviso y cargar el faltante desde el enlace.
3. Iniciar, sortear la primera ronda y cancelar una victoria con Escape. Confirmar después
   todos los resultados. Comprobar que se muestra la segunda ronda una sola vez.
4. Corregir una partida de la primera con motivo. Verificar selección, historial y cruces intactos.
5. Completar el suizo y comprobar el cierre explícito. Repetir con Top y verificar que el
   cuadro requiere confirmación y que los empates no están disponibles.
