-- Aplicación manual en la beta tras revisar el historial y aprobar la migración.
START TRANSACTION;
SET LOCAL search_path = public;
SET LOCAL lock_timeout = '5s';
DO $$
BEGIN
    IF (SELECT max("MigrationId") FROM "__EFMigrationsHistory") IS DISTINCT FROM '20261222190238_PlayerWithdrawals' THEN
        RAISE EXCEPTION 'Revisar el historial de migraciones antes de continuar';
    END IF;
END $$;
CREATE TABLE third_time_entries (
    "Id" uuid NOT NULL,
    "TournamentId" uuid NOT NULL,
    "Number" integer NOT NULL,
    "Kind" character varying(16) NOT NULL,
    "GuestId" uuid NOT NULL,
    "RecipientId" uuid,
    "Amount" numeric(14,2) NOT NULL,
    "Currency" character varying(3) NOT NULL,
    "Detail" character varying(500) NOT NULL,
    "Participants" uuid[],
    "Voids" uuid,
    "ActorPlayerId" uuid NOT NULL,
    "At" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_third_time_entries" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_third_time_entries_players_ActorPlayerId" FOREIGN KEY ("ActorPlayerId") REFERENCES players (id) ON DELETE RESTRICT,
    CONSTRAINT "FK_third_time_entries_third_time_events_TournamentId" FOREIGN KEY ("TournamentId") REFERENCES third_time_events ("TournamentId") ON DELETE RESTRICT
);

CREATE INDEX "IX_third_time_entries_ActorPlayerId" ON third_time_entries ("ActorPlayerId");

CREATE UNIQUE INDEX "IX_third_time_entries_TournamentId_Number" ON third_time_entries ("TournamentId", "Number");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261229133810_ThirdTimeEntries', '10.0.16');


GRANT SELECT, INSERT ON public.third_time_entries TO bestto_friendo_api;
COMMIT;
