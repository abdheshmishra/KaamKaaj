# KNOWN_ISSUES — Worker Marketplace

Open bugs, risks, blockers and workarounds. Close an item by moving it to "Resolved" with the date and evidence.

## Open

### KI-001 | 2026-11-30 | Blocks Phase 2 — .NET 10 SDK not installed
Installed SDKs: 5.0.408, 6.0.321, 9.0.101. Baseline targets .NET 10 LTS.
Action: install the .NET 10 SDK (https://dotnet.microsoft.com/download), then confirm with
`dotnet --list-sdks`. Fallback if blocked by IT policy: use .NET 9 temporarily and record a decision.
Note: PowerShell is blocked by group policy on this machine; commands are run in Git Bash.

### KI-002 | 2026-11-30 | Blocks Phase 2 — No working SQL Server instance
- `sqllocaldb` exists (instances `MSSQLLocalDB` v13.1 = SQL 2016, and `ProjectModels`), but
  `sqllocaldb start MSSQLLocalDB` fails: "SQL Server process failed to start".
- No default instance on `localhost`.
Action options: (a) install SQL Server 2022 Developer Edition (preferred) + SSMS; or (b) repair/recreate
LocalDB (`sqllocaldb delete MSSQLLocalDB` then `sqllocaldb create MSSQLLocalDB`) with a newer LocalDB;
or (c) SQL Server in Docker. Record the chosen instance in `07_Deployment/ENVIRONMENT_SETUP.md`.

### KI-003 | 2026-11-30 | Low — Git identity
Global `user.name` is `11616633`; `init.defaultBranch` is not set globally (repo was initialised with `main`).
Action: set a meaningful name/email for commits if desired (`git config user.name "..."`).

### KI-004 | 2026-11-29 | Risk — Open business decisions
Brand/domain, worker verification standard, payment fund flow, pricing policy (travel, inspection,
materials, tax, cancellation), pilot neighbourhoods, provider agreements/liability, privacy & location
retention, store accounts, support operations. To be resolved during Phase 1 SRS.

## Resolved
_None yet._
