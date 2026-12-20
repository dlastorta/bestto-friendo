# Bestto Friendo · Novedades / Release notes

[Español](#español) · [English](#english)

## Español

### Sin publicar

- Acceso por invitación en besttofriendo.com con correo verificado, biblioteca personal y organización de torneos.

- La beta verifica las migraciones de Neon antes del despliegue de la API. Los cambios destructivos requieren revisión manual.

- Al ingresar desde Mi cuenta se abre Inicio. El administrador puede editar las facciones y los límites de cada juego. El organizador puede corregir los mazos de invitados antes del inicio con motivo e historial.

Las entradas siguen el orden de integración en `main`. Las fechas corresponden a integraciones, no a despliegues.

### 2026-12-14

- [#24](https://github.com/dlastorta/bestto-friendo/pull/24) El menú y las pestañas separan las tareas del torneo. El organizador puede inscribir invitados sin cuenta y presentar su mazo una sola vez antes del inicio.

### 2026-12-12

- [#23](https://github.com/dlastorta/bestto-friendo/pull/23) El organizador puede planificar un encuentro después del torneo y registrar invitados, respuestas y asistencia. El módulo se habilita por separado.
- [#22](https://github.com/dlastorta/bestto-friendo/pull/22) El organizador puede adjuntar comprobantes privados en PDF, JPG o PNG de hasta 5 MiB por archivo. Al reemplazarlos, conserva las versiones anteriores.
- [#21](https://github.com/dlastorta/bestto-friendo/pull/21) Cada cliente tiene cuentas y datos separados. Finanzas permite registrar pagos y exenciones manuales y calcular una inscripción sugerida a partir del presupuesto.

### 2026-12-11

- [#20](https://github.com/dlastorta/bestto-friendo/pull/20) Se incorporaron límites de uso de la API y se verificaron los flujos de recuperación de cuentas.

### 2026-12-04

- [#19](https://github.com/dlastorta/bestto-friendo/pull/19) Los jugadores pueden verificar su correo y recuperar su cuenta. El acceso con Google requiere configuración y la vinculación de cuentas es explícita.
- [#18](https://github.com/dlastorta/bestto-friendo/pull/18) Los torneos pueden incluir un Top 8 opcional con sorteo registrado y avance por eliminación directa.
- [#17](https://github.com/dlastorta/bestto-friendo/pull/17) Swagger UI permite probar la API en desarrollo con sesión y protección CSRF.

### 2026-12-03

- [#16](https://github.com/dlastorta/bestto-friendo/pull/16) Los informes de metajuego muestran popularidad, resultados y puntos por torneo y formato con las presentaciones autorizadas.

### 2026-11-28

- [#15](https://github.com/dlastorta/bestto-friendo/pull/15) El organizador puede publicar resultados por enlace. Cada jugador decide si comparte su lista de cartas.

### 2026-11-27

- [#14](https://github.com/dlastorta/bestto-friendo/pull/14) El cierre del torneo conserva los resultados. Antes del primer cierre se puede regenerar la última ronda sin perder su historial.
- [#13](https://github.com/dlastorta/bestto-friendo/pull/13) El organizador puede generar rondas suizas con una primera ronda aleatoria y cruces posteriores según la clasificación.
- [#12](https://github.com/dlastorta/bestto-friendo/pull/12) En rondas con cantidad impar de jugadores, el organizador puede asignar un descanso con puntos según las reglas del torneo.
- [#11](https://github.com/dlastorta/bestto-friendo/pull/11) La clasificación incorpora Buchholz y el porcentaje de victorias de los rivales según el orden configurado.
- [#10](https://github.com/dlastorta/bestto-friendo/pull/10) El organizador y los jugadores inscriptos pueden consultar la tabla privada de posiciones.

### 2026-11-26

- [#9](https://github.com/dlastorta/bestto-friendo/pull/9) El organizador puede crear partidas y registrar resultados. Las correcciones conservan el motivo y el historial.
- [#8](https://github.com/dlastorta/bestto-friendo/pull/8) Al iniciar el torneo se fijan las reglas. Los cambios de mazo previos al inicio quedan registrados.
- [#7](https://github.com/dlastorta/bestto-friendo/pull/7) Los jugadores pueden inscribirse por enlace y presentar una copia privada de su mazo que se conserva aunque editen el original.

### 2026-11-25

- [#6](https://github.com/dlastorta/bestto-friendo/pull/6) Cada torneo admite su propia puntuación, política de descansos y orden de desempates.
- [#5](https://github.com/dlastorta/bestto-friendo/pull/5) Los organizadores pueden crear y consultar borradores privados de torneos.
- [#4](https://github.com/dlastorta/bestto-friendo/pull/4) Los jugadores pueden crear, editar y archivar mazos en su biblioteca privada sin perder versiones anteriores.
- [#3](https://github.com/dlastorta/bestto-friendo/pull/3) Se incorporaron cuentas y perfiles de jugador. La creación de juegos requiere permisos de administración del catálogo.

### 2026-11-24

- [#1](https://github.com/dlastorta/bestto-friendo/pull/1) Se aislaron las pruebas de disponibilidad de la base de datos y se corrigió la limpieza de la interfaz entre pruebas.
- [#2](https://github.com/dlastorta/bestto-friendo/pull/2) Se documentaron las propuestas de finanzas y encuentros posteriores al torneo para futuras entregas.

## English

### Unreleased

- Invitation-only access on besttofriendo.com with verified email, personal decks and tournament management.

- The beta checks Neon migrations before deploying the API. Destructive changes require manual review.

- Signing in from My Account opens Home. Catalog admins can edit each game’s factions and selection limits. Organizers can correct guest decks before the tournament starts. Each change records a reason and preserves the previous version.

Entries follow merge order on `main`. Dates refer to merges, not deployments.

### 2026-12-14

- [#24](https://github.com/dlastorta/bestto-friendo/pull/24) A new menu and tournament tabs group related tasks. Organizers can register guests without accounts and submit each guest’s deck once before play begins.

### 2026-12-12

- [#23](https://github.com/dlastorta/bestto-friendo/pull/23) Organizers can plan a post-tournament gathering and track guests, RSVPs and attendance. This module can be enabled independently.
- [#22](https://github.com/dlastorta/bestto-friendo/pull/22) Organizers can attach private PDF, JPG or PNG receipts up to 5 MiB each. Replacing a receipt keeps earlier versions available.
- [#21](https://github.com/dlastorta/bestto-friendo/pull/21) Each organization has separate accounts and data. Organizers can record payments and fee waivers manually and estimate entry fees from a budget.

### 2026-12-11

- [#20](https://github.com/dlastorta/bestto-friendo/pull/20) Added API usage limits and tested account recovery flows.

### 2026-12-04

- [#19](https://github.com/dlastorta/bestto-friendo/pull/19) Players can verify their email and recover their account. Google sign-in requires configuration, and linking an existing account is an explicit step.
- [#18](https://github.com/dlastorta/bestto-friendo/pull/18) Tournaments can include an optional single-elimination Top 8 bracket with an auditable draw.
- [#17](https://github.com/dlastorta/bestto-friendo/pull/17) Developers can explore the API locally using Swagger UI with session cookies and CSRF protection.

### 2026-12-03

- [#16](https://github.com/dlastorta/bestto-friendo/pull/16) Metagame reports show popularity, results and points by tournament and format using submissions players have agreed to share.

### 2026-11-28

- [#15](https://github.com/dlastorta/bestto-friendo/pull/15) Organizers can share results through a public link. Each player decides whether to share their decklist.

### 2026-11-27

- [#14](https://github.com/dlastorta/bestto-friendo/pull/14) Finalizing a tournament preserves its results. Before the first finalization, organizers can regenerate the last round while retaining its history.
- [#13](https://github.com/dlastorta/bestto-friendo/pull/13) Organizers can generate Swiss pairings with a random first round and subsequent rounds based on standings.
- [#12](https://github.com/dlastorta/bestto-friendo/pull/12) With an odd number of players, organizers can assign a bye worth the points set by the tournament rules.
- [#11](https://github.com/dlastorta/bestto-friendo/pull/11) Standings now apply Buchholz and opponents’ match-win percentage in the configured order.
- [#10](https://github.com/dlastorta/bestto-friendo/pull/10) Organizers and registered players can view private standings.

### 2026-11-26

- [#9](https://github.com/dlastorta/bestto-friendo/pull/9) Organizers can create matches and record results. Corrections retain the reason and previous results.
- [#8](https://github.com/dlastorta/bestto-friendo/pull/8) Starting a tournament locks in its rules. Deck changes made before the start are recorded.
- [#7](https://github.com/dlastorta/bestto-friendo/pull/7) Players can register through a link and submit a private deck snapshot that stays intact when they edit the original.

### 2026-11-25

- [#6](https://github.com/dlastorta/bestto-friendo/pull/6) Each tournament can have its own scoring system, bye policy and tiebreaker order.
- [#5](https://github.com/dlastorta/bestto-friendo/pull/5) Organizers can create and view private tournament drafts.
- [#4](https://github.com/dlastorta/bestto-friendo/pull/4) Players can create, edit and archive decks in a private library while keeping earlier revisions.
- [#3](https://github.com/dlastorta/bestto-friendo/pull/3) Added player accounts and profiles. Creating games requires catalog administrator permissions.

### 2026-11-24

- [#1](https://github.com/dlastorta/bestto-friendo/pull/1) Isolated database readiness tests and fixed UI cleanup between tests.
- [#2](https://github.com/dlastorta/bestto-friendo/pull/2) Documented proposals for tournament finances and post-tournament gatherings for future development.
