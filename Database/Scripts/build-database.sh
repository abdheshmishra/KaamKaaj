#!/usr/bin/env bash
# Builds a database from zero with every numbered script in this folder, in order, then runs them all a second time
# to show they are safe to repeat. Used by CI (D-124) and for local checks.
#
#   SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" bash Database/Scripts/build-database.sh WorkerMarketplace_CiCheck
#
# SQLCMD is the sqlcmd command with its server and sign-in options. The database is created if it doesn't exist.
set -euo pipefail

db="${1:?database name}"
here="$(cd "$(dirname "$0")" && pwd)"
scripts_dir="${SCRIPTS_DIR:-$here}" # where sqlcmd itself sees the scripts (CI runs sqlcmd inside the container)
sep=/
if [ -z "${SCRIPTS_DIR:-}" ] && command -v cygpath > /dev/null; then scripts_dir="$(cygpath -w "$here")"; sep='\\'; fi # Git Bash on Windows

$SQLCMD -b -I -Q "IF DB_ID(N'$db') IS NULL CREATE DATABASE [$db];"
for pass in 1 2; do
  for file in "$here"/[0-9][0-9][0-9]_*.sql; do
    name="$(basename "$file")"
    echo "pass $pass: $name"
    $SQLCMD -b -I -d "$db" -i "$scripts_dir$sep$name" > /dev/null
  done
done
count=$($SQLCMD -h -1 -W -d "$db" -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM [__EFMigrationsHistory]" | head -1 | tr -d '[:space:]')
echo "Database $db built: $count migrations recorded."
