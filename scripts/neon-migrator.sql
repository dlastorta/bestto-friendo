-- Ejecutar una vez como propietario en la base de la beta.
BEGIN;
CREATE ROLE bf_migrator NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;
CREATE SCHEMA bf_deploy;
REVOKE ALL ON SCHEMA bf_deploy FROM PUBLIC;
GRANT USAGE ON SCHEMA bf_deploy, public TO bf_migrator;
GRANT SELECT ON public."__EFMigrationsHistory" TO bf_migrator;

-- El rol de CI nunca recibe SQL arbitrario para ejecutar como propietario.
CREATE FUNCTION bf_deploy.apply_step(previous_id text, next_id text, ef_version text, commands text[])
RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $$
DECLARE
    cmd text;
    parts text[];
    ident CONSTANT text := '([a-z_][a-z0-9_]*|"[A-Za-z_][A-Za-z0-9_]*")';
    datatype CONSTANT text := '(integer|bigint|smallint|boolean|uuid|text|date|timestamp with time zone|numeric|character varying\([1-9][0-9]{0,4}\))';
    suffix CONSTANT text := '( NOT NULL DEFAULT (?:TRUE|FALSE|-?[0-9]+))?';
    relation_name text;
BEGIN
    PERFORM pg_advisory_xact_lock(726103101);
    IF (SELECT max("MigrationId") FROM public."__EFMigrationsHistory") IS DISTINCT FROM previous_id
       OR next_id <= previous_id OR next_id !~ '^[0-9]{14}_[A-Za-z0-9_]+$'
       OR ef_version !~ '^[0-9]+\.[0-9]+\.[0-9]+$' OR coalesce(cardinality(commands), 0) = 0 THEN
        RAISE EXCEPTION 'Invalid migration sequence';
    END IF;
    FOREACH cmd IN ARRAY commands LOOP
        parts := regexp_match(cmd COLLATE "C", '^ALTER TABLE ' || ident || ' ADD ' || ident || ' ' || datatype || suffix || '$');
        IF parts IS NOT NULL THEN
            relation_name := trim(both '"' from parts[1]);
            IF relation_name = '__EFMigrationsHistory' OR octet_length(relation_name) > 63
               OR octet_length(trim(both '"' from parts[2])) > 63 THEN
                RAISE EXCEPTION 'Manual review required';
            END IF;
            EXECUTE format('ALTER TABLE public.%I ADD COLUMN %I %s%s',
                relation_name, trim(both '"' from parts[2]), parts[3], parts[4]);
        ELSE
            RAISE EXCEPTION 'Manual review required';
        END IF;
    END LOOP;
    INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES (next_id,ef_version);
END $$;
REVOKE ALL ON FUNCTION bf_deploy.apply_step(text,text,text,text[]) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION bf_deploy.apply_step(text,text,text,text[]) TO bf_migrator;
COMMIT;
