#!/usr/bin/env bash
# Daily backup (NFR-REL-003, step 11.5, D-128): a full database backup with checksums, checked straight away, plus an
# archive of the uploaded files folder; old backups are removed after KEEP_DAYS; optionally copied to a second place.
# Run once a day on the database server (Task Scheduler or cron: see Documentation/07_Deployment/OPERATIONS.md).
#
#   SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" bash Database/Operations/backup-database.sh WorkerMarketplace_Dev
#
# Settings (environment variables):
#   SQLCMD          sqlcmd with server and sign-in options (required)
#   BACKUP_DIR      folder for the backups, as the SQL Server service sees it (default: the server's backup folder).
#                   The SQL Server service account must be able to write there.
#   FILES_ROOT      the API's uploaded files folder (Files:LocalRoot); archived next to the backup when set
#   COPY_DIR        a second place (another disk or a network share) that every new backup is copied to
#   KEEP_DAYS       days to keep backups in BACKUP_DIR and COPY_DIR (default 14; 0 = never remove)
# Exit code 0 only when the backup was written AND checked. Anything else must alert someone.
set -euo pipefail

db="${1:?database name}"
keep_days="${KEEP_DAYS:-14}"
stamp="$(date -u +%Y%m%d_%H%M%S)"

sql() { $SQLCMD -b -h -1 -W -Q "SET NOCOUNT ON; $1" | tr -d '\r'; }

backup_dir="${BACKUP_DIR:-$(sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400))" | head -1)}"
[ -n "$backup_dir" ] || { echo "No BACKUP_DIR and the server has no default backup folder." >&2; exit 2; }
sep='\'
case "$backup_dir" in /*) sep=/ ;; esac # a Linux server (for example the CI container)
file="${backup_dir%[\\/]}$sep${db}_${stamp}.bak"

echo "Backing up $db to $file"
started=$(date +%s)
sql "BACKUP DATABASE [$db] TO DISK = N'$file' WITH CHECKSUM, INIT, NAME = N'$db daily $stamp';" > /dev/null
sql "RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM;" > /dev/null
size=$(sql "SELECT TOP 1 CAST(backup_size / 1048576.0 AS decimal(10,1)) FROM msdb.dbo.backupset s
  JOIN msdb.dbo.backupmediafamily m ON m.media_set_id = s.media_set_id
  WHERE m.physical_device_name = N'$file' ORDER BY s.backup_finish_date DESC" | head -1)
echo "Backup written and checked: ${size} MB in $(( $(date +%s) - started )) s."

# The rest works on the folder itself, so it runs on the database server (skipped where the folder isn't visible).
local_dir="$backup_dir"
if command -v cygpath > /dev/null; then local_dir="$(cygpath -u "$backup_dir")"; fi

if [ -n "${FILES_ROOT:-}" ]; then
  archive="$local_dir/files_${stamp}.tar.gz"
  tar -czf "$archive" -C "$FILES_ROOT" .
  echo "Uploaded files archived: $archive ($(du -h "$archive" | cut -f1))."
fi

if [ -n "${COPY_DIR:-}" ]; then
  mkdir -p "$COPY_DIR"
  cp "$local_dir/${db}_${stamp}.bak" "$COPY_DIR/"
  if [ -n "${FILES_ROOT:-}" ]; then cp "$local_dir/files_${stamp}.tar.gz" "$COPY_DIR/"; fi
  echo "Copied to $COPY_DIR."
fi

if [ "$keep_days" -gt 0 ]; then
  for dir in "$local_dir" ${COPY_DIR:+"$COPY_DIR"}; do
    if ! ls "$dir" > /dev/null 2>&1; then
      echo "Warning: old backups not removed: this account can't read $dir (set BACKUP_DIR to a folder both can use)." >&2
      continue
    fi
    removed=$(find "$dir" -maxdepth 1 \( -name "${db}_*.bak" -o -name 'files_*.tar.gz' \) -mtime +"$keep_days" -print -delete | wc -l)
    [ "$removed" -eq 0 ] || echo "Removed $removed backups older than $keep_days days from $dir."
  done
fi
echo "Done."
