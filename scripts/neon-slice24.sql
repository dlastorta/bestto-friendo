-- Aplicación manual en la beta tras revisar el historial y aprobar la migración.
START TRANSACTION;
SET LOCAL search_path = public;
SET LOCAL lock_timeout = '5s';
DO $$
BEGIN
    IF (SELECT max("MigrationId") FROM "__EFMigrationsHistory") IS DISTINCT FROM '20261221181232_PlanSwissRounds' THEN
        RAISE EXCEPTION 'Revisar el historial de migraciones antes de continuar';
    END IF;
END $$;
CREATE TABLE tournament_withdrawals (
    "TournamentId" uuid NOT NULL,
    "Number" integer NOT NULL,
    "PlayerId" uuid NOT NULL,
    "Round" integer NOT NULL,
    "Undo" boolean NOT NULL,
    "Reason" character varying(500) NOT NULL,
    "ActorPlayerId" uuid NOT NULL,
    "RecordedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_tournament_withdrawals" PRIMARY KEY ("TournamentId", "Number"),
    CONSTRAINT "FK_tournament_withdrawals_tournaments_TournamentId" FOREIGN KEY ("TournamentId") REFERENCES tournaments ("Id") ON DELETE RESTRICT
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261222190238_PlayerWithdrawals', '10.0.16');

GRANT SELECT, INSERT ON TABLE public.tournament_withdrawals TO bestto_friendo_api;
COMMIT;
