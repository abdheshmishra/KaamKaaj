#!/usr/bin/env bash
# Restore drill (NFR-REL-003, step 11.5, D-128): restores a backup into a THROWAWAY database, checks it, times it
# and removes it again. Proves a backup can really be used. Run before the pilot and then once a month.
# The same steps restore for real after an incident (OPERATIONS.md), with a real target name.
#
#   SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" bash Database/Operations/restore-drill.sh <backup file> [source database]
#
# The backup file path is as the SQL Server service sees it. With a source database the drill also compares the
# tables and migrations with it. Settings:
#   SQLCMD        sqlcmd with server and sign-in options (required)
#   DRILL_DB      name of the throwaway database (default <name in the backup>_RestoreDrill); it must end in
#                 _RestoreDrill and must not exist yet, so the drill can never overwrite a real database
#   KEEP_DRILL_DB 1 = leave the restored database in place for a look (default: removed at the end)
# Exit code 0 only when every check passed.
set -euo pipefail

file="${1:?backup file}"
source_db="${2:-}"
sql() { $SQLCMD -b -h -1 -W -s '|' -Q "SET NOCOUNT ON; $1" | tr -d '\r'; }
failures=0
check() { # check <name> <ok:0/1> <detail>
  if [ "$2" = 1 ]; then echo "  ok    $1: $3"; else echo "  FAIL  $1: $3"; failures=$((failures + 1)); fi
}

backup_db=$(sql "DECLARE @h TABLE (BackupName nvarchar(128), BackupDescription nvarchar(255), BackupType smallint,
  ExpirationDate datetime, Compressed bit, Position smallint, DeviceType tinyint, UserName nvarchar(128),
  ServerName nvarchar(128), DatabaseName nvarchar(128), DatabaseVersion int, DatabaseCreationDate datetime,
  BackupSize numeric(20,0), FirstLSN numeric(25,0), LastLSN numeric(25,0), CheckpointLSN numeric(25,0),
  DatabaseBackupLSN numeric(25,0), BackupStartDate datetime, BackupFinishDate datetime, SortOrder smallint,
  CodePage smallint, UnicodeLocaleId int, UnicodeComparisonStyle int, CompatibilityLevel tinyint,
  SoftwareVendorId int, SoftwareVersionMajor int, SoftwareVersionMinor int, SoftwareVersionBuild int,
  MachineName nvarchar(128), Flags int, BindingId uniqueidentifier, RecoveryForkId uniqueidentifier,
  Collation nvarchar(128), FamilyGUID uniqueidentifier, HasBulkLoggedData bit, IsSnapshot bit, IsReadOnly bit,
  IsSingleUser bit, HasBackupChecksums bit, IsDamaged bit, BeginsLogChain bit, HasIncompleteMetaData bit,
  IsForceOffline bit, IsCopyOnly bit, FirstRecoveryForkID uniqueidentifier, ForkPointLSN numeric(25,0),
  RecoveryModel nvarchar(60), DifferentialBaseLSN numeric(25,0), DifferentialBaseGUID uniqueidentifier,
  BackupTypeDescription nvarchar(60), BackupSetGUID uniqueidentifier, CompressedBackupSize bigint,
  Containment tinyint, KeyAlgorithm nvarchar(32), EncryptorThumbprint varbinary(20), EncryptorType nvarchar(32),
  LastValidRestoreTime datetime, TimeZone nvarchar(32), CompressionAlgorithm nvarchar(32));
  INSERT INTO @h EXEC('RESTORE HEADERONLY FROM DISK = N''$file''');
  SELECT DatabaseName + '|' + CONVERT(varchar(19), BackupFinishDate, 126) + '|'
    + CAST(DATEDIFF(minute, BackupFinishDate, GETDATE()) AS varchar(20)) FROM @h;" | head -1)
[ -n "$backup_db" ] || { echo "Can't read the backup header of $file" >&2; exit 2; }
IFS='|' read -r backup_name finished age_minutes <<< "$backup_db"
drill_db="${DRILL_DB:-${backup_name}_RestoreDrill}"
case "$drill_db" in *_RestoreDrill) ;; *) echo "DRILL_DB must end in _RestoreDrill (got $drill_db)." >&2; exit 2 ;; esac
if [ "$(sql "SELECT COUNT(*) FROM sys.databases WHERE name = N'$drill_db'" | head -1)" != 0 ]; then
  echo "$drill_db already exists; remove it first (a drill never overwrites a database)." >&2; exit 2
fi

echo "Restore drill: $file"
echo "  backup of $backup_name, finished $finished (server time), $age_minutes minutes ago"
started=$(date +%s)

# Each data and log file of the backup goes to the server's default folders under a new name.
data_dir=$(sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))" | head -1)
log_dir=$(sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(400))" | head -1)
moves=$(sql "DECLARE @f TABLE (LogicalName nvarchar(128), PhysicalName nvarchar(260), Type char(1),
  FileGroupName nvarchar(128), Size numeric(20,0), MaxSize numeric(20,0), FileId bigint, CreateLSN numeric(25,0),
  DropLSN numeric(25,0), UniqueId uniqueidentifier, ReadOnlyLSN numeric(25,0), ReadWriteLSN numeric(25,0),
  BackupSizeInBytes bigint, SourceBlockSize int, FileGroupId int, LogGroupGUID uniqueidentifier,
  DifferentialBaseLSN numeric(25,0), DifferentialBaseGUID uniqueidentifier, IsReadOnly bit, IsPresent bit,
  TDEThumbprint varbinary(32), SnapshotUrl nvarchar(360));
  INSERT INTO @f EXEC('RESTORE FILELISTONLY FROM DISK = N''$file''');
  SELECT CAST(STRING_AGG(CAST('MOVE N''' + LogicalName + ''' TO N''' + CASE Type WHEN 'L' THEN N'$log_dir' ELSE N'$data_dir' END
    + N'$drill_db' + '_' + CAST(FileId AS varchar(10)) + CASE Type WHEN 'L' THEN '.ldf' ELSE '.mdf' END + '''' AS nvarchar(max)), ', ') AS nvarchar(3000)) -- not max: sqlcmd cuts max values at 256 characters
  FROM @f;" | head -1)
if ! out=$(sql "RESTORE DATABASE [$drill_db] FROM DISK = N'$file' WITH CHECKSUM, $moves, RECOVERY;" 2>&1); then
  echo "$out" >&2; echo "Restore drill FAILED: the restore itself did not work." >&2; exit 1
fi
echo "$out" | grep -v '^Processed ' | sed 's/^/  /'
restored=$(date +%s)
echo "  restored into $drill_db in $((restored - started)) s"

echo "Checks:"
integrity=$($SQLCMD -h -1 -W -d "$drill_db" -Q "DBCC CHECKDB WITH NO_INFOMSGS, ALL_ERRORMSGS" 2>&1 | tr -d '\r' | grep -v '^$' || true)
check "database integrity (DBCC CHECKDB)" "$([ -z "$integrity" ] && echo 1 || echo 0)" "${integrity:-no errors}"

tables=$(sql "SELECT COUNT(*) FROM [$drill_db].sys.tables WHERE is_ms_shipped = 0" | head -1)
migrations=$(sql "SELECT COUNT(*) FROM [$drill_db].dbo.[__EFMigrationsHistory]" | head -1)
last_migration=$(sql "SELECT MAX(MigrationId) FROM [$drill_db].dbo.[__EFMigrationsHistory]" | head -1)
check "tables" "$([ "$tables" -gt 0 ] && echo 1 || echo 0)" "$tables"
check "migration history" "$([ "$migrations" -gt 0 ] && echo 1 || echo 0)" "$migrations, last $last_migration"

unbalanced=$(sql "SELECT COUNT(*) FROM (SELECT JournalId FROM [$drill_db].pay.LedgerEntries GROUP BY JournalId
  HAVING SUM(Debit) <> SUM(Credit)) j" | head -1)
journals=$(sql "SELECT COUNT(DISTINCT JournalId) FROM [$drill_db].pay.LedgerEntries" | head -1)
check "ledger balanced" "$([ "$unbalanced" = 0 ] && echo 1 || echo 0)" "$journals journals, $unbalanced unbalanced"

echo "  rows in the main tables:"
sql "SELECT s.name + '.' + t.name, SUM(p.rows) FROM [$drill_db].sys.tables t
  JOIN [$drill_db].sys.schemas s ON s.schema_id = t.schema_id
  JOIN [$drill_db].sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
  WHERE t.name IN ('Users','Providers','Bookings','Payments','LedgerEntries','Cases','Files','AuditLogs','Reviews')
  GROUP BY s.name, t.name ORDER BY 1" | sed 's/^/    /'

if [ -n "$source_db" ]; then
  src_tables=$(sql "SELECT COUNT(*) FROM [$source_db].sys.tables WHERE is_ms_shipped = 0" | head -1)
  src_migrations=$(sql "SELECT COUNT(*) FROM [$source_db].dbo.[__EFMigrationsHistory]" | head -1)
  check "same tables as $source_db" "$([ "$tables" = "$src_tables" ] && echo 1 || echo 0)" "$tables / $src_tables"
  check "same migrations as $source_db" "$([ "$migrations" = "$src_migrations" ] && echo 1 || echo 0)" \
    "$migrations / $src_migrations"
  # Rows may only have grown in the source since the backup (append-only history, nothing deleted in normal use).
  shrunk=$(sql "SELECT COUNT(*) FROM (
      SELECT s.name sch, t.name tbl, SUM(p.rows) n FROM [$drill_db].sys.tables t JOIN [$drill_db].sys.schemas s ON s.schema_id = t.schema_id
        JOIN [$drill_db].sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1) GROUP BY s.name, t.name) d
    JOIN (
      SELECT s.name sch, t.name tbl, SUM(p.rows) n FROM [$source_db].sys.tables t JOIN [$source_db].sys.schemas s ON s.schema_id = t.schema_id
        JOIN [$source_db].sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1) GROUP BY s.name, t.name) c
    ON c.sch = d.sch AND c.tbl = d.tbl WHERE c.n < d.n AND d.tbl LIKE '%Log%'" | head -1)
  check "audit and history logs not shorter in $source_db" "$([ "$shrunk" = 0 ] && echo 1 || echo 0)" "$shrunk shorter"
fi

finished_at=$(date +%s)
rto=$((finished_at - started))
check "restore time within RTO (8 h)" "$([ "$rto" -lt 28800 ] && echo 1 || echo 0)" "$rto s"
check "backup age within RPO (24 h)" "$([ "$age_minutes" -le 1440 ] && echo 1 || echo 0)" "$age_minutes minutes"

if [ "${KEEP_DRILL_DB:-0}" = 1 ]; then
  echo "Kept $drill_db (KEEP_DRILL_DB=1). Remove it when done: DROP DATABASE [$drill_db]."
else
  sql "ALTER DATABASE [$drill_db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$drill_db];" > /dev/null
  echo "Removed $drill_db."
fi

if [ "$failures" -gt 0 ]; then echo "Restore drill FAILED: $failures check(s)."; exit 1; fi
echo "Restore drill passed in $rto s."
