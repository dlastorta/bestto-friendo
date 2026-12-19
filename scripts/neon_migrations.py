"""Apply only additive EF migrations from the reviewed main branch."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys

BASE = "20261219120829_EditGameFactions"
ID = re.compile(r"[0-9]{14}_[A-Za-z0-9_]+")
IDENT = r'(?:[a-z_][a-z0-9_]*|"[A-Za-z_][A-Za-z0-9_]*")'
ADD = re.compile(
    rf'ALTER TABLE {IDENT} ADD {IDENT} '
    r'(?:integer|bigint|smallint|boolean|uuid|text|date|timestamp with time zone|numeric|character varying\([1-9][0-9]{0,4}\))'
    r'(?: NOT NULL DEFAULT (?:TRUE|FALSE|-?[0-9]+))?')
PROJECT = ["-p", "backend/TournamentManager.Infrastructure", "-s", "backend/TournamentManager.Api"]


def ef(*args):
    # Never build or run application code with the live credential.
    return subprocess.check_output(
        ["dotnet", "tool", "run", "dotnet-ef", "migrations", *args, "--no-build", *PROJECT],
        text=True, env={**os.environ, "ConnectionStrings__TournamentDb": "Host=localhost;Database=design_only"})


def prepare():
    ids = [m["id"] for m in json.loads(ef("list", "--no-connect", "--json"))]
    if ids != sorted(set(ids)) or any(not ID.fullmatch(i) for i in ids):
        raise ValueError("Invalid EF migration IDs")
    scripts = {ids[i]: ef("script", ids[i - 1], ids[i]) for i in range(ids.index(BASE) + 1, len(ids))}
    return ids, scripts


def step(previous, current, sql):
    # Accept only complete EF transactions. PostgreSQL independently checks each operation.
    pattern = (r'START TRANSACTION;\s*(.*?)\s*INSERT INTO "__EFMigrationsHistory" '
               r'\("MigrationId", "ProductVersion"\)\s*VALUES \('
               + re.escape("'" + current + "'") + r", '([0-9]+\.[0-9]+\.[0-9]+)'\);\s*COMMIT;")
    match = re.fullmatch(pattern, sql.strip(), re.S)
    if not match or not match[1].endswith(";"):
        raise ValueError(f"{current} requires manual review")
    commands = [s.strip() for s in match[1][:-1].split(";")]
    if any(not ADD.fullmatch(c) for c in commands):
        raise ValueError(f"{current} requires manual review")
    array = ",".join("'" + c + "'" for c in commands)
    return f"SELECT bf_deploy.apply_step('{previous}', '{current}', '{match[2]}', ARRAY[{array}]);"


def plan(ids, scripts, history):
    if BASE not in history or history != ids[:len(history)]:
        raise ValueError("Unexpected EF history. Manual review required.")
    return [step(ids[i - 1], ids[i], scripts[ids[i]]) for i in range(len(history), len(ids))]


def database(sql):
    result = subprocess.run(["psql", "-XAtqw", "-v", "ON_ERROR_STOP=1"],
                            input=sql, text=True, capture_output=True)
    if result.returncode:
        # Connection diagnostics and SQL may contain private data.
        raise RuntimeError("Database check failed or migration needs manual review. See docs/NEON_MIGRATIONS.md")
    return result.stdout.splitlines()


def apply(manifest):
    ids, scripts = manifest
    if not ids or any(not ID.fullmatch(i) for i in ids) or ids != sorted(set(ids)):
        raise ValueError("Invalid migration manifest")
    history = database('SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY 1;')
    statements = plan(ids, scripts, history)
    if statements:
        database("BEGIN;\nSET LOCAL lock_timeout = '5s';\nSET LOCAL statement_timeout = '60s';\n"
                 + "\n".join(statements) + "\nCOMMIT;")
    if database('SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY 1;') != ids:
        raise RuntimeError("EF history mismatch")
    print(f"Verified {len(ids)} migrations. Applied {len(statements)}.")


if __name__ == "__main__":
    mode, path = sys.argv[1:]
    if mode == "prepare":
        Path(path).write_text(json.dumps(prepare()))
    elif mode == "apply":
        if not os.environ.get("PGPASSWORD") or not re.fullmatch(r"ep-[a-z0-9-]+\.[a-z0-9.-]+\.neon\.tech", os.environ.get("PGHOST", "")):
            sys.exit("Missing or invalid Neon environment settings")
        os.environ.update(PGUSER="bf_migrator", PGDATABASE="neondb", PGSSLMODE="verify-full",
                          PGSSLROOTCERT="/etc/ssl/certs/ca-certificates.crt", PGCONNECT_TIMEOUT="15")
        apply(json.loads(Path(path).read_text()))
    else:
        sys.exit("Unknown command")
