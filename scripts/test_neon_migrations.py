import unittest
from neon_migrations import BASE, plan

NEXT = "20261220000000_NewField"
SQL = f"""START TRANSACTION;
ALTER TABLE games ADD "Optional" text;
INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('{NEXT}', '10.0.16');
COMMIT;"""


class MigrationTests(unittest.TestCase):
    def test_only_pending(self):
        self.assertEqual([], plan([BASE, NEXT], {}, [BASE, NEXT]))
        self.assertIn('ADD "Optional" text', plan([BASE, NEXT], {NEXT: SQL}, [BASE])[0])

    def test_invalid_history(self):
        for history in ([], [NEXT], [BASE, NEXT, NEXT]):
            with self.assertRaises(ValueError):
                plan([BASE, NEXT], {}, history)

    def test_manual_review(self):
        for statement in ("DROP TABLE games", "DELETE FROM games", "UPDATE games SET version=0",
                          "ALTER TABLE games DROP COLUMN name", "ALTER TABLE games RENAME TO other",
                          "ALTER TABLE games ADD field integer NOT NULL",
                          "ALTER TABLE games ADD col text; TRUNCATE games", r"\! echo test"):
            with self.assertRaises(ValueError):
                plan([BASE, NEXT], {NEXT: SQL.replace('ALTER TABLE games ADD "Optional" text', statement)}, [BASE])
