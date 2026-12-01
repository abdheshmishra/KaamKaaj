"""
Adds append-only trigger SQL to the newest EF Core migration (D-040).

Usage (from the repository root, after `dotnet dotnet-ef migrations add <Name> ...`):
    python -I Database/Tools/add_append_only_triggers.py prv.ApplicationChecks [schema.Table ...]

The table/column lists are read from AppendOnlyTables.cs. The trigger SQL is written out in full inside the migration
(wrapped in EXEC so the idempotent review script is valid), so the migration never changes when the list grows later.
A test (DatabaseModelTests) fails if a migration is missing a trigger defined in code.
"""
import glob
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.join(ROOT, "Backend", "src", "WorkerMarketplace.Infrastructure", "Persistence")


def trigger_sql(schema, table, protected, changeable):
    check = " OR ".join("UPDATE([%s])" % c for c in protected)
    if changeable:
        message = "%s.%s is append-only: only %s can change." % (schema, table, ", ".join(changeable))
    else:
        message = "%s.%s is append-only: rows cannot be changed." % (schema, table)
    return "\n".join([
        "CREATE TRIGGER [%s].[TR_%s_AppendOnly] ON [%s].[%s] AFTER UPDATE, DELETE AS" % (schema, table, schema, table),
        "BEGIN",
        "    SET NOCOUNT ON;",
        "    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;",
        "    IF NOT EXISTS (SELECT 1 FROM inserted)",
        "        THROW 51000, '%s.%s is append-only: rows cannot be deleted.', 1;" % (schema, table),
        "    IF " + check,
        "        THROW 51001, '%s', 1;" % message,
        "END",
    ])


def main(names):
    source = open(os.path.join(BASE, "AppendOnlyTables.cs"), encoding="utf-8").read()
    definitions = re.findall(r'new\("(\w+)", "(\w+)",\s*\[(.*?)\],\s*\[(.*?)\]\)', source, re.S)
    columns = lambda text: re.findall(r'"(\w+)"', text)
    selected = [d for d in definitions if d[0] + "." + d[1] in names]
    if len(selected) != len(names):
        sys.exit("Unknown table(s): %s" % (set(names) - {d[0] + "." + d[1] for d in selected}))

    up = ("\n            // Append-only tables: a trigger rejects DELETE and changes to protected columns (DATABASE_SCHEMA §1).\n"
          "            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.\n")
    down = ""
    for schema, table, protected, changeable in selected:
        body = trigger_sql(schema, table, columns(protected), columns(changeable)).replace("'", "''").replace('"', '""')
        up += '            migrationBuilder.Sql(@"EXEC(N\'\n%s\')");\n\n' % body
        down += '            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [%s].[TR_%s_AppendOnly];");\n' % (schema, table)

    migration = sorted(f for f in glob.glob(os.path.join(BASE, "Migrations", "*.cs"))
                       if "Designer" not in f and "Snapshot" not in f)[-1]
    text = open(migration, encoding="utf-8-sig").read()
    end_of_up = text.rindex("        }\n", 0, text.index("        /// <inheritdoc />\n        protected override void Down"))
    text = text[:end_of_up] + up.rstrip("\n") + "\n" + text[end_of_up:]
    marker = "protected override void Down(MigrationBuilder migrationBuilder)\n        {\n"
    position = text.index(marker) + len(marker)
    text = text[:position] + down + "\n" + text[position:]
    with open(migration, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print("Triggers added to", os.path.basename(migration))


if __name__ == "__main__":
    main(sys.argv[1:])
