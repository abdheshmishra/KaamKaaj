# OPERATIONS — backups, restore, monitoring and incidents

Step 11.5 (D-128). Covers NFR-REL-003 (daily backups, restore tested, RPO ≤ 24 h, RTO ≤ 8 h) and NFR-OBS-001
(health checks, logs, error monitoring, business figures). The real server is chosen in step 11.6 (OD-19), so the
commands here use placeholders: `<server>`, `D:\Backups`, `C:\WorkerMarketplace\logs`. All scripts run in Git Bash
(Windows) or bash (Linux) and need `sqlcmd`.

| Target | What it means for the pilot | How it is met |
|---|---|---|
| RPO ≤ 24 h | at most one day of data may be lost | one full backup every night, checked straight away, copied off the server |
| RTO ≤ 8 h | back in service within 8 hours | restore drill: 5–7 s on this PC for 33–64 MB; the steps below are written out in full |

## 1. Daily backup

`Database/Operations/backup-database.sh <database>` does, in order:

1. a full backup with checksums (`BACKUP DATABASE … WITH CHECKSUM`) to `BACKUP_DIR\<database>_<UTC time>.bak`;
2. reads the backup back (`RESTORE VERIFYONLY … WITH CHECKSUM`); a damaged file fails the run;
3. archives the uploaded files folder (`FILES_ROOT`, the API's `Files:LocalRoot`) as `files_<UTC time>.tar.gz`;
4. copies both to a second place (`COPY_DIR`: another disk or a network share, ideally another building);
5. removes backups older than `KEEP_DAYS` (default 14) from both places.

Exit code 0 only when the backup was written and checked. Example, nightly at 01:30:

```bash
SQLCMD="sqlcmd -S <server> -E" BACKUP_DIR='D:\Backups' FILES_ROOT=/c/WorkerMarketplace/files \
  COPY_DIR=//backup-nas/worker-marketplace KEEP_DAYS=14 \
  bash Database/Operations/backup-database.sh WorkerMarketplace >> /d/Backups/backup.log 2>&1
```

- **Windows:** Task Scheduler → Create Task → "Run whether user is logged on or not", trigger daily 01:30, action
  `"C:\Program Files\Git\bin\bash.exe" -c "<the command above>"`. Under Settings, tick "If the task fails, restart
  every 15 minutes, up to 3 times".
- **Linux:** `30 1 * * * <the command above>` in the crontab of the service account.
- `BACKUP_DIR` must be writable by the SQL Server service account **and** readable by the account running the script
  (for the archive, copy and clean-up). The SQL Server default backup folder usually isn't readable by others; the
  script then still backs up but warns that it could not remove old files.
- Backups contain personal data (phones, addresses, documents). Keep `BACKUP_DIR` and `COPY_DIR` closed to everyone
  except the operators and the service accounts. Encrypt the off-site copy (for example BitLocker on the disk).
- The health check (section 3) raises an alarm when the newest backup is older than 26 hours.

## 2. Restore drill (before the pilot, then monthly)

`Database/Operations/restore-drill.sh <backup file> [source database]` restores the backup into a **throwaway**
database (`<name>_RestoreDrill`), checks it, times it and removes it. It refuses any name that does not end in
`_RestoreDrill` and any database that already exists, so it can never overwrite a real database.

Checks: `DBCC CHECKDB` (no errors), tables and migration history present, every ledger journal balanced, row counts
of the main tables, and, with a source database, the same tables and migrations as the source and no audit / history
log shorter in the source than in the backup. Then the time (RTO) and the backup's age (RPO).

```bash
SQLCMD="sqlcmd -S <server> -E" bash Database/Operations/restore-drill.sh 'D:\Backups\WorkerMarketplace_20270101_013000.bak' WorkerMarketplace
```

Record each drill (date, backup, time taken, result) in the operations log. CI does a backup and drill of its own
test database on every push, so the scripts themselves stay working (D-128).

Results on this PC (2026-12-24, SQL Server Express 2022):

| Database | Backup | Restore + all checks | Result |
|---|---|---|---|
| WorkerMarketplace_Dev (99 bookings, 48 ledger journals, 430 audit entries) | 32.9 MB, 1 s | 5 s | passed |
| WorkerMarketplace_Load (304 workers, 522 users, 5,553 bookings) | 64.1 MB, 1 s | 7 s | passed |

## 3. Health and log checks

`Tools/operations/check-health.sh`, every 5 minutes (Task Scheduler / cron), exit code 1 = a person must look:

| Setting | Check | Problem when |
|---|---|---|
| `API_URL` | `/health/live` and `/health/ready` (database reachable) | not 200, not `Healthy`, or slower than `SLOW_MS` (2 s) |
| `LOG_DIR` | JSON log files of the last `LOG_HOURS` (24) | any **Fatal** entry; more than `MAX_ERRORS` (20) errors; no log written at all |
| `BACKUP_DIR` | newest `.bak` file | older than `BACKUP_MAX_HOURS` (26), or none |

```bash
API_URL=https://<api host> LOG_DIR=/c/WorkerMarketplace/logs BACKUP_DIR=/d/Backups \
  bash Tools/operations/check-health.sh >> /c/WorkerMarketplace/logs/health.log 2>&1
```

How the alarm reaches a person is chosen with the hosting in 11.6: the scheduler's failure e-mail, or a free uptime
service that calls `/health/ready` from outside (that also catches the whole server being down, which a check on the
server itself cannot).

**Log files.** Outside Development the API writes one JSON object per line to the console. On the server also write
them to daily files that the check reads (Serilog file sink, already part of the server; settings as environment
variables or in the production settings of step 11.6):

```
Serilog__WriteTo__0__Name=File
Serilog__WriteTo__0__Args__path=C:/WorkerMarketplace/logs/api-.json
Serilog__WriteTo__0__Args__rollingInterval=Day
Serilog__WriteTo__0__Args__retainedFileCountLimit=30
Serilog__WriteTo__0__Args__formatter=Serilog.Formatting.Compact.RenderedCompactJsonFormatter, Serilog.Formatting.Compact
```

Use a full Windows path (`C:/…`), not a Git Bash path (`/c/…`). Every request line has its `CorrelationId`; a user who
reports an error can read it from the error message (`traceId`), and `grep <id> api-*.json` finds every line of that
request. OTP codes, tokens and document contents are never logged (NFR-SEC-006).

**What raises Fatal.** Messages the server logs as critical are Fatal in the files, for example the nightly ledger check
finding an unbalanced journal (`LedgerCheck`). Treat any Fatal as an incident.

**Business figures.** The admin website's dashboard (today's bookings, open cases, waiting payouts and KYC) and the
`pilot-metrics` report (Reports page, CSV export) are the daily business view. Check them each morning in the pilot.

**Data-keeping job (D-130).** Every 6 hours the server removes old uploads and records as set in Settings → Data
keeping (`PILOT_CHECKLIST.md` §6). It logs "Data keeping removed …" when it removed something and "The data-keeping
job failed" (an error, counted by `check-health.sh`) when it could not run; it tries again 6 hours later.

## 4. Incidents

General order for every incident: **1)** write down the time and what was seen; **2)** contain (stop the harm);
**3)** fix; **4)** check (`check-health.sh`, a test booking); **5)** tell the affected people; **6)** write a short
report (what happened, why, how long, what changes) in `KNOWN_ISSUES.md` or the operations log within 2 days.

### 4.1 Database lost or damaged — restore from backup

Signs: `/health/ready` not Healthy, database errors in the log, DBCC errors, data deleted by mistake.

1. **Stop the API** (all instances) so nothing writes to a half-broken database. Put up the maintenance notice if
   there is one.
2. Pick the backup: the newest that passed its check (`backup.log`). After a mistaken delete pick the last backup
   **before** the mistake. Copy it from `COPY_DIR` if the main disk is gone.
3. Restore it under the drill name and keep it:
   ```bash
   SQLCMD="sqlcmd -S <server> -E" KEEP_DRILL_DB=1 bash Database/Operations/restore-drill.sh '<backup file>'
   ```
   Every check must pass. If not, try the previous backup.
4. Keep the broken database for investigation and put the restored one in its place:
   ```sql
   ALTER DATABASE [WorkerMarketplace] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
   ALTER DATABASE [WorkerMarketplace] MODIFY NAME = [WorkerMarketplace_Broken_20270101];
   ALTER DATABASE [WorkerMarketplace_Broken_20270101] SET MULTI_USER;
   ALTER DATABASE [WorkerMarketplace_RestoreDrill] MODIFY NAME = [WorkerMarketplace];
   ```
   (The restored files keep their `_RestoreDrill_N` file names; that is fine.) Give the API's database account its
   rights again if the server's logins changed.
5. If the server is newer than the backup (migrations added after the backup), run the missing numbered scripts from
   `Database/Scripts` (they are safe to repeat).
6. Restore the uploaded files from the `files_*.tar.gz` of the same night into `Files:LocalRoot`.
7. Start the API, run `check-health.sh`, sign in to the admin website, make a test booking.
8. **What was lost:** everything after the backup time. Payments: the reconciliation (at start-up, then every 6 hours,
   looking back 7 days) compares the payment company's daily report with the platform; payments the company took
   after the backup show up as "missing on platform" differences on the admin website for staff to settle. Bookings made in the gap: tell those customers and workers (SMS) to book
   again. Record the gap (from–to) in the report.

### 4.2 SMS company down

Signs: sign-in codes not arriving, SMS send errors in the log, customers calling.

- Existing users stay signed in (sessions last; only new sign-ins need a code). Bookings, payments and the apps
  keep working; in-app notifications still arrive. Only SMS messages (codes, booking SMS) are delayed or lost.
- Check the SMS company's status page / support. Don't raise OTP limits to "help": repeated tries only fill the queue.
- Tell users on the website / social page: "Sign-in codes are delayed; if you are signed in, the app works."
- When it is back: notifications waiting in the outbox are retried automatically; nothing to replay by hand.
- If it lasts more than a day and a second SMS company has been set up (decided with the hosting in 11.6), change
  `Sms:Provider` and its keys, then restart.

### 4.3 Payment company down

Signs: checkout pages failing, payment errors in the log, payments stuck "Pending".

- Cash bookings are not affected. Online payments can't start; payments already taken are safe at the payment company.
- There is no switch to hide online payment yet (KI-057): tell customers (website notice, support line) to choose cash
  for now, and workers to accept cash.
- Don't mark anything paid by hand. When the company is back, the reconciliation (at start-up, then every 6 hours, or
  "run now" on the admin website) compares its daily reports of the last 7 days with the platform. A payment the company
  completed while the platform still shows it unpaid appears as a difference for staff to settle; nothing changes by
  itself.

### 4.4 Suspected data leak

Signs: personal data seen outside, a lost staff laptop or password, unknown admin activity in the audit log, an
alert from someone outside.

1. **Contain at once:**
   - deactivate the affected staff accounts (admin website → Staff → Deactivate; this ends their sessions);
   - change any secret that may be exposed: database password, `Auth:SigningKey` (all access tokens stop working),
     `Otp:HashKey`, `Files:LinkSigningKey` (all file links stop working), SMS and payment keys — in the secret store,
     then restart the API;
   - to sign **everyone** out (all customers, workers and staff), also end all sessions:
     ```sql
     UPDATE idn.UserSessions SET RevokedAt = SYSUTCDATETIME(), RevokedReason = 'SecurityIncident' WHERE RevokedAt IS NULL;
     UPDATE idn.RefreshTokens SET RevokedAt = SYSUTCDATETIME() WHERE RevokedAt IS NULL;
     ```
2. **Keep evidence:** copy the log files and the audit log (`SELECT * FROM ops.AuditLogs WHERE OccurredAt >= '<from>'`,
   saved to a file; the admin website's Audit page shows the same) before anything is cleaned up. Take a database backup now (it is evidence too) and keep it apart.
3. **Find out:** which data (phones, names, addresses, KYC documents, payment details — the app stores no card
   numbers), whose, from when, how. The audit log records who opened KYC documents and changed money or accounts.
4. **Tell:** the owner the same day. The people affected, and any authority the law requires, as soon as the scope is
   known — what was exposed, what was done, what they should do (for example watch for fake calls asking for codes).
   The wording and legal duties are the owner's decision (privacy notice, OD-09).
5. **Fix and report** as in the general order above.

## 5. Contacts (to fill in before the pilot)

| Role | Name | Phone | When |
|---|---|---|---|
| Owner / decision maker | | | every incident |
| Server / database operator | | | 4.1, alarms |
| SMS company support | | | 4.2 |
| Payment company support | | | 4.3 |
